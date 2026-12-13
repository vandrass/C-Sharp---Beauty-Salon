using BeautySalon.Api.Auth;
using BeautySalon.Api.Features.Scheduling;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Infrastructure.Email;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BeautySalon.Api.Features.Portal;

/// <summary>
/// A signed-in customer books, sees and cancels their own appointments (backlog E8-4, E8-5). Same booking rules as
/// the front desk, plus the owner's online policy; the database still rejects any overlap (ADR 0006, 0011).
/// </summary>
public static class PortalBookingEndpoints
{
    public const string CancelledOnlineReason = "Cancelled online by the customer";

    public static IEndpointRouteBuilder MapPortalBookingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/portal/appointments").WithTags("Client portal").RequireAuthorization(Policies.Portal);
        group.MapGet("/", ListAsync).WithName("ListMyAppointments");
        group.MapPost("/", BookAsync).WithName("BookOnline");
        group.MapPost("/{id:guid}/cancel", CancelAsync).WithName("CancelOnline");
        return app;
    }

    internal static async Task<Results<Ok<MyAppointmentsResponse>, ProblemHttpResult>> ListAsync(
        HttpContext http, AppDbContext db, SalonTimeZone zone, TimeProvider clock, CancellationToken ct)
    {
        if (await CurrentCustomer.IdAsync(http, db, ct) is not { } customerId)
        {
            return NotLinked();
        }

        var policy = await db.OnlineBookingPolicies.AsNoTracking().FirstAsync(ct);
        var currency = await db.SalonProfiles.AsNoTracking().Select(s => s.Currency).FirstAsync(ct);
        var now = clock.GetUtcNow();
        var rows = await (
            from a in db.Appointments.AsNoTracking()
            where a.CustomerId == customerId
            join s in db.StaffMembers on a.StaffMemberId equals s.Id
            orderby a.StartsAt
            select new { Appointment = a, s.FirstName }).ToListAsync(ct);

        MyAppointment ToItem(Appointment a, string staffFirstName)
        {
            var start = zone.ToLocal(a.StartsAt);
            var end = zone.ToLocal(a.EndsAt);
            var cancellable = a.Status is AppointmentStatus.Booked or AppointmentStatus.Requested && a.StartsAt > now && policy.CanCancel(a.StartsAt, now);
            return new MyAppointment(
                a.Id, a.ServiceName, DateOnly.FromDateTime(start.DateTime), TimeOnly.FromDateTime(start.DateTime), TimeOnly.FromDateTime(end.DateTime),
                staffFirstName, a.Price, a.Status, cancellable, a.BookedOnline);
        }

        var upcoming = rows.Where(r => r.Appointment.EndsAt > now && r.Appointment.Status is AppointmentStatus.Booked or AppointmentStatus.Requested or AppointmentStatus.CheckedIn)
            .Select(r => ToItem(r.Appointment, r.FirstName)).ToList();
        var upcomingIds = upcoming.Select(u => u.Id).ToHashSet();
        var past = rows.Where(r => !upcomingIds.Contains(r.Appointment.Id))
            .OrderByDescending(r => r.Appointment.StartsAt)
            .Select(r => ToItem(r.Appointment, r.FirstName)).ToList();

        return TypedResults.Ok(new MyAppointmentsResponse(currency, policy.CancellationHours, upcoming, past));
    }

    internal static async Task<Results<Created<MyAppointment>, ProblemHttpResult>> BookAsync(
        OnlineBookingRequest request, HttpContext http, AppDbContext db, SalonTimeZone zone, TimeProvider clock,
        ICalendarNotifier notifier, IEmailOutbox outbox, IOptions<AppUrlOptions> urls, CancellationToken ct)
    {
        if (await CurrentCustomer.IdAsync(http, db, ct) is not { } customerId)
        {
            return NotLinked();
        }

        var policy = await db.OnlineBookingPolicies.AsNoTracking().FirstAsync(ct);
        var now = clock.GetUtcNow();
        var startsAt = zone.ToInstant(request.Date, request.StartTime);
        policy.EnsureCanBook(startsAt, request.Date, zone.LocalDate(now), now);

        var customer = await db.Customers.FirstAsync(c => c.Id == customerId, ct);
        var service = await db.Services.FirstOrDefaultAsync(s => s.Id == request.ServiceId && s.ArchivedAt == null, ct);
        if (service is null)
        {
            return Problem(StatusCodes.Status404NotFound, "service.not_found", "This service is not available.");
        }

        // "Anyone": the first qualified staff member who is free at that time (same engine as the slot list).
        var availability = await SchedulingEndpoints.GetAvailabilityAsync(service.Id, request.Date, db, zone, clock, request.StaffMemberId, customerId, null, ct);
        var free = availability.Result is Ok<List<StaffSlots>> ok
            ? ok.Value!.Where(s => s.Slots.Contains(request.StartTime)).Select(s => s.StaffMemberId).ToList()
            : [];
        if (free.Count == 0)
        {
            return Problem(StatusCodes.Status409Conflict, "appointment.slot_taken", "That time is no longer available. Pick another time.");
        }

        var staff = await db.StaffMembers.FirstAsync(s => s.Id == free[0], ct);
        var endsAt = startsAt.AddMinutes(service.DurationMinutes);
        var timeOff = await db.TimeOff.Where(t => t.StaffMemberId == staff.Id && t.StartsAt < endsAt && t.EndsAt > startsAt).ToListAsync(ct);
        BookingRules.EnsureCanBook(customer, staff, service, startsAt, zone, timeOff, clock);

        var appointment = Appointment.BookOnline(customer, staff, service, startsAt, policy.RequiresApproval, clock);
        db.Appointments.Add(appointment);
        var salon = await db.SalonProfiles.AsNoTracking().FirstAsync(ct);
        if (customer.Email is { } email)
        {
            outbox.Enqueue(EmailTemplates.BookingReceived(
                email, customer.FullName, Summary(appointment, staff.FirstName, salon.Currency, zone), policy.RequiresApproval,
                MyAppointmentsLink(urls.Value), salon, customer.PreferredLanguage));
        }

        await db.SaveChangesAsync(ct); // exclusion constraints reject a slot taken a moment ago → 409
        await notifier.ChangedAsync(startsAt);

        var item = new MyAppointment(
            appointment.Id, appointment.ServiceName, request.Date, request.StartTime, TimeOnly.FromDateTime(zone.ToLocal(appointment.EndsAt).DateTime),
            staff.FirstName, appointment.Price, appointment.Status, policy.CanCancel(appointment.StartsAt, now), true);
        return TypedResults.Created($"/api/portal/appointments/{appointment.Id}", item);
    }

    internal static async Task<Results<NoContent, NotFound, ProblemHttpResult>> CancelAsync(
        Guid id, CancelOnlineRequest? request, HttpContext http, AppDbContext db, TimeProvider clock, ICalendarNotifier notifier, CancellationToken ct)
    {
        if (await CurrentCustomer.IdAsync(http, db, ct) is not { } customerId)
        {
            return NotLinked();
        }

        // Another customer's appointment is "not found", not "forbidden": don't confirm that it exists.
        var appointment = await db.Appointments.FirstOrDefaultAsync(a => a.Id == id && a.CustomerId == customerId, ct);
        if (appointment is null)
        {
            return TypedResults.NotFound();
        }

        var policy = await db.OnlineBookingPolicies.AsNoTracking().FirstAsync(ct);
        policy.EnsureCanCancel(appointment.StartsAt, clock.GetUtcNow());
        appointment.Cancel(string.IsNullOrWhiteSpace(request?.Reason) ? CancelledOnlineReason : $"{CancelledOnlineReason}: {request.Reason.Trim()}", clock);
        await db.SaveChangesAsync(ct);
        await notifier.ChangedAsync(appointment.StartsAt);
        return TypedResults.NoContent();
    }

    internal static BookingSummary Summary(Appointment a, string staffName, string currency, SalonTimeZone zone) =>
        new(a.ServiceName, zone.ToLocal(a.StartsAt), staffName, a.Price, currency);

    internal static string MyAppointmentsLink(AppUrlOptions urls) => $"{urls.PublicUrl.TrimEnd('/')}/my/appointments";

    private static ProblemHttpResult NotLinked() =>
        Problem(StatusCodes.Status403Forbidden, "account.not_confirmed", "Confirm your email address first.");

    private static ProblemHttpResult Problem(int status, string code, string detail) =>
        TypedResults.Problem(detail, statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
