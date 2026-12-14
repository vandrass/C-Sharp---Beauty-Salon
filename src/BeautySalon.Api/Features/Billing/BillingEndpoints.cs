using BeautySalon.Api.Auth;
using BeautySalon.Api.Common;
using BeautySalon.Api.Features.Scheduling;
using BeautySalon.Domain.Billing;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Settings;
using BeautySalon.Infrastructure.Documents;
using BeautySalon.Infrastructure.Email;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Features.Billing;

public static class BillingEndpoints
{
    public static IEndpointRouteBuilder MapBillingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/invoices").WithTags("Billing").RequireAuthorization(Policies.BackOffice);
        group.MapGet("/", ListAsync).WithName("ListInvoices");
        group.MapGet("/{id:guid}", GetAsync).WithName("GetInvoice");
        group.MapGet("/{id:guid}/pdf", PdfAsync).WithName("GetInvoicePdf");
        group.MapPost("/", CreateAsync).RequireAuthorization(Policies.BillingManage).WithName("CreateInvoice");
        group.MapPut("/{id:guid}/discount", SetDiscountAsync).RequireAuthorization(Policies.BillingManage).WithName("SetInvoiceDiscount");
        group.MapPost("/{id:guid}/issue", IssueAsync).RequireAuthorization(Policies.BillingManage).WithName("IssueInvoice");
        group.MapPost("/{id:guid}/payments", RecordPaymentAsync).RequireAuthorization(Policies.BillingManage).WithName("RecordPayment");
        group.MapPost("/{id:guid}/refunds", RecordRefundAsync).RequireAuthorization(Policies.BillingRefund).WithName("RecordRefund");
        group.MapPost("/{id:guid}/email", EmailAsync).RequireAuthorization(Policies.BillingManage).WithName("EmailInvoice");
        group.MapPost("/{id:guid}/void", VoidAsync).RequireAuthorization(Policies.BillingVoid).WithName("VoidInvoice");
        group.MapDelete("/{id:guid}", DeleteDraftAsync).RequireAuthorization(Policies.BillingManage).WithName("DeleteDraftInvoice");

        app.MapGet("/api/v1/appointments/billable", BillableAsync).RequireAuthorization(Policies.BackOffice).WithTags("Billing").WithName("ListBillableAppointments");
        return app;
    }

    /// <summary>Filters: status (Draft/Issued/Void), unpaid (issued with a balance), search (customer or number), issue-date range.</summary>
    internal static async Task<Ok<PagedResponse<InvoiceSummaryResponse>>> ListAsync(
        AppDbContext db, InvoiceStatus? status, bool unpaid = false, string? search = null, DateOnly? from = null, DateOnly? to = null,
        int? page = null, int? pageSize = null, CancellationToken ct = default)
    {
        var (p, size) = Paging.Normalize(page, pageSize);
        var query = db.Invoices.AsNoTracking();
        if (status is { } s)
        {
            query = query.Where(i => i.Status == s);
        }

        if (unpaid)
        {
            query = query.Where(i => i.Status == InvoiceStatus.Issued && i.PaidAmount < i.Total);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = PersistenceExtensions.LikeContains(search.Trim());
            query = query.Where(i => EF.Functions.ILike(i.CustomerName, pattern, "\\") || (i.Number != null && EF.Functions.ILike(i.Number, pattern, "\\")));
        }

        if (from is { } f)
        {
            query = query.Where(i => i.IssueDate >= f);
        }

        if (to is { } t)
        {
            query = query.Where(i => i.IssueDate <= t);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(i => i.Status == InvoiceStatus.Draft) // drafts first: they need attention
            .ThenByDescending(i => i.NumberYear).ThenByDescending(i => i.NumberSequence).ThenByDescending(i => i.CreatedAt)
            .Skip((p - 1) * size).Take(size).ToListAsync(ct);

        return TypedResults.Ok(new PagedResponse<InvoiceSummaryResponse>(items.ConvertAll(InvoiceSummaryResponse.From), p, size, total));
    }

    internal static async Task<Results<Ok<InvoiceResponse>, NotFound>> GetAsync(Guid id, AppDbContext db, CancellationToken ct) =>
        await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct) is { } invoice
            ? TypedResults.Ok(InvoiceResponse.From(invoice))
            : TypedResults.NotFound();

    /// <summary>Completed appointments of a customer that are not on an active invoice yet (optionally on one local date).</summary>
    internal static async Task<Ok<List<AppointmentResponse>>> BillableAsync(
        Guid customerId, AppDbContext db, SalonTimeZone zone, DateOnly? date = null, CancellationToken ct = default)
    {
        var invoiced = db.Invoices.SelectMany(i => i.Lines).Where(l => l.Active && l.AppointmentId != null).Select(l => l.AppointmentId!.Value);
        var query = db.Appointments.Where(a => a.CustomerId == customerId && a.Status == AppointmentStatus.Completed && !invoiced.Contains(a.Id));
        if (date is { } d)
        {
            var (start, end) = zone.DayBounds(d);
            query = query.Where(a => a.StartsAt >= start && a.StartsAt < end);
        }

        return TypedResults.Ok(await AppointmentQueries.ListAsync(db, zone, query, ct));
    }

    internal static async Task<Results<Created<InvoiceResponse>, ProblemHttpResult>> CreateAsync(
        CreateInvoiceRequest request, AppDbContext db, SalonTimeZone zone, TimeProvider clock, CancellationToken ct)
    {
        var ids = request.AppointmentIds.Distinct().ToList();
        var appointments = await db.Appointments.Where(a => ids.Contains(a.Id)).ToListAsync(ct);
        if (appointments.Count != ids.Count)
        {
            return TypedResults.Problem("One or more appointments were not found.", statusCode: StatusCodes.Status404NotFound);
        }

        var alreadyInvoiced = await db.Invoices.SelectMany(i => i.Lines)
            .AnyAsync(l => l.Active && l.AppointmentId != null && ids.Contains(l.AppointmentId.Value), ct);
        if (alreadyInvoiced)
        {
            return Problems.Conflict("invoice.appointment_already_invoiced", "One of these appointments is already on another invoice.");
        }

        var customerId = appointments[0].CustomerId;
        var customer = await db.Customers.FirstAsync(c => c.Id == customerId, ct);
        var salon = await db.SalonProfiles.FirstAsync(ct);
        var rate = TaxRate.For(zone.LocalDate(clock.GetUtcNow()), await db.TaxRates.ToListAsync(ct));

        var invoice = Invoice.CreateDraft(customer, appointments, salon, rate, clock);
        var staffIds = appointments.Select(a => a.StaffMemberId).Distinct().ToList();
        var staffNames = await db.StaffMembers.Where(s => staffIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.FirstName + " " + s.LastName, ct);
        foreach (var line in invoice.Lines)
        {
            var appointment = appointments.Single(a => a.Id == line.AppointmentId);
            line.Describe(zone.LocalDate(appointment.StartsAt), staffNames[appointment.StaffMemberId]);
        }

        db.Invoices.Add(invoice);
        await db.SaveChangesAsync(ct); // unique index guards against a concurrent invoice for the same appointment
        return TypedResults.Created($"/api/v1/invoices/{invoice.Id}", InvoiceResponse.From(invoice));
    }

    internal static async Task<Results<Ok<InvoiceResponse>, NotFound>> SetDiscountAsync(
        Guid id, SetDiscountRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (invoice is null)
        {
            return TypedResults.NotFound();
        }

        db.ExpectVersion(invoice, request.Version);
        invoice.SetDiscount(request.Type, request.Value, clock);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(InvoiceResponse.From(invoice));
    }

    /// <summary>Assigns the next gapless number inside one transaction with the status change.</summary>
    internal static async Task<Results<Ok<InvoiceResponse>, NotFound>> IssueAsync(
        Guid id, IssueInvoiceRequest request, AppDbContext db, SalonTimeZone zone, TimeProvider clock, CancellationToken ct)
    {
        // The retrying execution strategy needs user transactions wrapped like this.
        return await db.Database.CreateExecutionStrategy().ExecuteAsync<Results<Ok<InvoiceResponse>, NotFound>>(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == id, ct);
            if (invoice is null)
            {
                return TypedResults.NotFound();
            }

            db.ExpectVersion(invoice, request.Version);
            var customer = await db.Customers.FirstAsync(c => c.Id == invoice.CustomerId, ct);
            var today = zone.LocalDate(clock.GetUtcNow());
            var rate = TaxRate.For(today, await db.TaxRates.ToListAsync(ct));

            invoice.EnsureCanIssue();
            var sequence = await InvoiceNumbers.NextAsync(db, today.Year, ct);
            invoice.Issue(today.Year, sequence, today, customer, rate, clock);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return TypedResults.Ok(InvoiceResponse.From(invoice));
        });
    }

    internal static async Task<Results<Ok<InvoiceResponse>, NotFound>> RecordPaymentAsync(
        Guid id, RecordPaymentRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (invoice is null)
        {
            return TypedResults.NotFound();
        }

        // Row version check is automatic: two cashiers paying the same balance at once → one gets 409.
        invoice.RecordPayment(request.Method, request.Amount, request.Reference, clock);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(InvoiceResponse.From(invoice));
    }

    internal static async Task<Results<Ok<InvoiceResponse>, NotFound>> RecordRefundAsync(
        Guid id, RecordRefundRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (invoice is null)
        {
            return TypedResults.NotFound();
        }

        invoice.RecordRefund(request.Method, request.Amount, request.Reason, clock);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(InvoiceResponse.From(invoice));
    }

    /// <summary>Queues the receipt PDF by email (customer's address unless another is given). Sent by the outbox worker.</summary>
    internal static async Task<Results<Accepted, NotFound, ProblemHttpResult>> EmailAsync(
        Guid id, EmailInvoiceRequest request, AppDbContext db, IEmailOutbox outbox, CancellationToken ct)
    {
        var invoice = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct);
        if (invoice is null)
        {
            return TypedResults.NotFound();
        }

        if (invoice.Status != InvoiceStatus.Issued)
        {
            return TypedResults.Problem("Only issued invoices can be emailed.", statusCode: StatusCodes.Status400BadRequest);
        }

        var to = string.IsNullOrWhiteSpace(request.To) ? invoice.CustomerEmail : request.To.Trim();
        if (to is null)
        {
            return TypedResults.Problem("The customer has no email address. Enter one.", statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?> { ["code"] = "invoice.no_email" });
        }

        var salon = await db.SalonProfiles.AsNoTracking().FirstAsync(ct);
        var language = await db.Customers.Where(c => c.Id == invoice.CustomerId).Select(c => c.PreferredLanguage).FirstOrDefaultAsync(ct);
        outbox.Enqueue(EmailTemplates.InvoiceReceipt(invoice, salon, to, language));
        await db.SaveChangesAsync(ct);
        return TypedResults.Accepted($"/api/v1/invoices/{id}");
    }

    internal static async Task<Results<Ok<InvoiceResponse>, NotFound>> VoidAsync(
        Guid id, VoidInvoiceRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (invoice is null)
        {
            return TypedResults.NotFound();
        }

        invoice.Void(request.Reason, clock);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(InvoiceResponse.From(invoice));
    }

    internal static async Task<Results<NoContent, NotFound>> DeleteDraftAsync(Guid id, AppDbContext db, CancellationToken ct)
    {
        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (invoice is null)
        {
            return TypedResults.NotFound();
        }

        invoice.EnsureDeletable();
        db.Invoices.Remove(invoice);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    internal static async Task<Results<FileContentHttpResult, NotFound, ProblemHttpResult>> PdfAsync(
        Guid id, AppDbContext db, SalonTimeZone zone, CancellationToken ct)
    {
        var invoice = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct);
        if (invoice is null)
        {
            return TypedResults.NotFound();
        }

        if (invoice.Status == InvoiceStatus.Draft || invoice.IssuedAt is null)
        {
            return TypedResults.Problem("Issue the invoice before printing it.", statusCode: StatusCodes.Status400BadRequest);
        }

        var salon = await db.SalonProfiles.AsNoTracking().FirstAsync(ct);
        var pdf = InvoicePdf.Render(invoice, salon, zone.ToLocal);
        return TypedResults.File(pdf, "application/pdf", $"invoice-{invoice.Number}.pdf");
    }
}
