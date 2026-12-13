using System.Text.Json;
using BeautySalon.Api.Auth;
using BeautySalon.Api.Common;
using BeautySalon.Domain.Billing;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Features.Customers;

public static class CustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/customers").WithTags("Customers").RequireAuthorization(Policies.BackOffice);

        group.MapGet("/", ListAsync).WithName("ListCustomers");
        group.MapGet("/{id:guid}", GetAsync).WithName("GetCustomer");
        group.MapPost("/", CreateAsync).RequireAuthorization(Policies.CustomersManage).WithName("CreateCustomer");
        group.MapPut("/{id:guid}", UpdateAsync).RequireAuthorization(Policies.CustomersManage).WithName("UpdateCustomer");
        group.MapPost("/{id:guid}/archive", ArchiveAsync).RequireAuthorization(Policies.CustomersManage).WithName("ArchiveCustomer");
        group.MapPost("/{id:guid}/restore", RestoreAsync).RequireAuthorization(Policies.CustomersManage).WithName("RestoreCustomer");
        group.MapGet("/{id:guid}/export", ExportAsync).RequireAuthorization(Policies.CustomersPrivacy).WithName("ExportCustomerData");
        group.MapPost("/{id:guid}/anonymize", AnonymizeAsync).RequireAuthorization(Policies.CustomersPrivacy).WithName("AnonymizeCustomer");

        return app;
    }

    /// <summary>Search by name, phone (any formatting) or email. Paged, ordered by last name.</summary>
    internal static async Task<Ok<PagedResponse<CustomerResponse>>> ListAsync(
        AppDbContext db, string? search, bool includeArchived = false, int? page = null, int? pageSize = null,
        CancellationToken ct = default)
    {
        var (p, size) = Paging.Normalize(page, pageSize);
        var query = db.Customers.AsNoTracking();

        if (!includeArchived)
        {
            query = query.Where(c => c.ArchivedAt == null);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var pattern = PersistenceExtensions.LikeContains(term);
            var digits = new string([.. term.Where(char.IsAsciiDigit)]);
            var phonePattern = digits.Length >= 3 ? $"%{digits}%" : null;

            query = query.Where(c =>
                EF.Functions.ILike(c.FirstName + " " + c.LastName, pattern, "\\")
                || EF.Functions.ILike(c.LastName + " " + c.FirstName, pattern, "\\")
                || (c.Email != null && EF.Functions.ILike(c.Email, pattern, "\\"))
                || (phonePattern != null && c.Phone != null && EF.Functions.Like(c.Phone, phonePattern)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ThenBy(c => c.Id)
            .Skip((p - 1) * size).Take(size)
            .ToListAsync(ct);

        return TypedResults.Ok(new PagedResponse<CustomerResponse>(items.ConvertAll(CustomerResponse.From), p, size, total));
    }

    internal static async Task<Results<Ok<CustomerResponse>, NotFound>> GetAsync(Guid id, AppDbContext db, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        return customer is null ? TypedResults.NotFound() : TypedResults.Ok(CustomerResponse.From(customer));
    }

    internal static async Task<Created<CustomerResponse>> CreateAsync(
        SaveCustomerRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var customer = Customer.Create(request.ToDetails(), clock);
        customer.SetPreferredLanguage(request.PreferredLanguage, clock);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created($"/api/v1/customers/{customer.Id}", CustomerResponse.From(customer));
    }

    internal static async Task<Results<Ok<CustomerResponse>, NotFound, ProblemHttpResult>> UpdateAsync(
        Guid id, SaveCustomerRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (request.Version is not { } version)
        {
            return TypedResults.Problem("Version is required when updating.", statusCode: StatusCodes.Status400BadRequest);
        }

        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (customer is null)
        {
            return TypedResults.NotFound();
        }

        db.ExpectVersion(customer, version);
        customer.Update(request.ToDetails(), clock);
        customer.SetPreferredLanguage(request.PreferredLanguage, clock);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(CustomerResponse.From(customer));
    }

    internal static Task<Results<Ok<CustomerResponse>, NotFound>> ArchiveAsync(Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        ChangeAsync(id, db, c => c.Archive(clock), ct);

    internal static Task<Results<Ok<CustomerResponse>, NotFound>> RestoreAsync(Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        ChangeAsync(id, db, c => c.Restore(clock), ct);

    /// <summary>Right of access: the customer's profile, visits and invoices as JSON.</summary>
    internal static async Task<Results<FileContentHttpResult, NotFound>> ExportAsync(
        Guid id, AppDbContext db, SalonTimeZone zone, TimeProvider clock, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        if (customer is null)
        {
            return TypedResults.NotFound();
        }

        var appointments = await (
            from a in db.Appointments.AsNoTracking()
            where a.CustomerId == id
            join s in db.StaffMembers on a.StaffMemberId equals s.Id
            orderby a.StartsAt
            select new { a.StartsAt, a.ServiceName, Staff = s.FirstName + " " + s.LastName, a.Status, a.Price, a.Notes }).ToListAsync(ct);

        var invoices = await db.Invoices.AsNoTracking()
            .Where(i => i.CustomerId == id && i.Status != InvoiceStatus.Draft)
            .OrderBy(i => i.IssueDate)
            .Select(i => new CustomerDataInvoice(
                i.Number, i.IssueDate, i.Status.ToString(), i.Currency, i.Total, i.PaidAmount, i.RefundedAmount,
                i.Lines.Select(l => l.Description).ToList()))
            .ToListAsync(ct);

        var salon = await db.SalonProfiles.AsNoTracking().Select(s => s.Name).FirstOrDefaultAsync(ct) ?? string.Empty;
        var export = new CustomerDataExport(
            clock.GetUtcNow(),
            salon,
            CustomerResponse.From(customer),
            [.. appointments.Select(a =>
            {
                var local = zone.ToLocal(a.StartsAt);
                return new CustomerDataAppointment(
                    DateOnly.FromDateTime(local.DateTime), TimeOnly.FromDateTime(local.DateTime), a.ServiceName, a.Staff, a.Status.ToString(), a.Price, a.Notes);
            })],
            invoices);

        var json = JsonSerializer.SerializeToUtf8Bytes(export, ExportJson);
        return TypedResults.File(json, "application/json", $"customer-data-{id}.json");
    }

    /// <summary>
    /// Right to erasure: removes the customer's personal data everywhere the app keeps it (profile, appointment notes,
    /// invoice contact snapshot, queued emails) in one transaction. Issued invoices keep the name (tax law, ADR 0009).
    /// </summary>
    internal static async Task<Results<Ok<CustomerResponse>, NotFound>> AnonymizeAsync(
        Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        return await db.Database.CreateExecutionStrategy().ExecuteAsync<Results<Ok<CustomerResponse>, NotFound>>(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (customer is null)
            {
                return TypedResults.NotFound();
            }

            var emails = new[] { customer.Email }
                .Concat(await db.Invoices.Where(i => i.CustomerId == id && i.CustomerEmail != null).Select(i => i.CustomerEmail).ToListAsync(ct))
                .OfType<string>().Select(e => e.ToLowerInvariant()).Distinct().ToList();

            customer.Anonymize(clock);
            foreach (var appointment in await db.Appointments.Where(a => a.CustomerId == id).ToListAsync(ct))
            {
                appointment.ErasePersonalNotes(clock);
            }

            foreach (var invoice in await db.Invoices.Where(i => i.CustomerId == id).ToListAsync(ct))
            {
                invoice.EraseCustomerContact(customer.FullName, clock);
            }

            await db.SaveChangesAsync(ct);
            foreach (var email in emails)
            {
                // Sent and pending emails to this address hold the address, name and receipt text.
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM outbox_messages WHERE lower(payload ->> 'To') = {email}", ct);
            }

            await tx.CommitAsync(ct);
            return TypedResults.Ok(CustomerResponse.From(customer));
        });
    }

    private static readonly JsonSerializerOptions ExportJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private static async Task<Results<Ok<CustomerResponse>, NotFound>> ChangeAsync(
        Guid id, AppDbContext db, Action<Customer> change, CancellationToken ct)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (customer is null)
        {
            return TypedResults.NotFound();
        }

        change(customer);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(CustomerResponse.From(customer));
    }
}
