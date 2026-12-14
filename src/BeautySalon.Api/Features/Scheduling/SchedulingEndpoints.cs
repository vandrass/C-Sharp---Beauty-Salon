using BeautySalon.Api.Auth;
using BeautySalon.Api.Common;
using BeautySalon.Api.Features.Portal;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Infrastructure.Email;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BeautySalon.Api.Features.Scheduling;

public static class SchedulingEndpoints
{
    public static IEndpointRouteBuilder MapSchedulingEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization(Policies.BackOffice);

        api.MapGet("/calendar", GetDayAsync).WithTags("Calendar").WithName("GetCalendarDay");
        api.MapGet("/availability", GetAvailabilityAsync).WithTags("Calendar").WithName("GetAvailability");

        var appointments = api.MapGroup("/appointments").WithTags("Appointments");
        appointments.MapGet("/{id:guid}", GetAsync).WithName("GetAppointment");
        appointments.MapPost("/", BookAsync).RequireAuthorization(Policies.SchedulingManage).WithName("BookAppointment");
        appointments.MapPost("/{id:guid}/reschedule", RescheduleAsync).RequireAuthorization(Policies.SchedulingManage).WithName("RescheduleAppointment");
        // Front desk for any appointment; a stylist (Staff role) only for their own (ADR 0009).
        appointments.MapPost("/{id:guid}/check-in", (Guid id, HttpContext http, AppDbContext db, SalonTimeZone zone, TimeProvider clock, ICalendarNotifier notifier, CancellationToken ct) =>
            ProgressAsync(id, http, db, zone, notifier, a => a.CheckIn(clock), ct)).WithName("CheckInAppointment");
        appointments.MapPost("/{id:guid}/complete", (Guid id, HttpContext http, AppDbContext db, SalonTimeZone zone, TimeProvider clock, ICalendarNotifier notifier, CancellationToken ct) =>
            ProgressAsync(id, http, db, zone, notifier, a => a.Complete(clock), ct)).WithName("CompleteAppointment");
        appointments.MapPost("/{id:guid}/no-show", (Guid id, HttpContext http, AppDbContext db, SalonTimeZone zone, TimeProvider clock, ICalendarNotifier notifier, CancellationToken ct) =>
            ProgressAsync(id, http, db, zone, notifier, a => a.MarkNoShow(clock), ct)).WithName("MarkAppointmentNoShow");
        appointments.MapPost("/{id:guid}/confirm", ConfirmAsync).RequireAuthorization(Policies.SchedulingManage).WithName("ConfirmAppointmentRequest");
        appointments.MapPost("/{id:guid}/decline", DeclineAsync).RequireAuthorization(Policies.SchedulingManage).WithName("DeclineAppointmentRequest");
        appointments.MapPost("/{id:guid}/cancel", (Guid id, CancelRequest request, AppDbContext db, SalonTimeZone zone, TimeProvider clock, ICalendarNotifier notifier, CancellationToken ct) =>
            ChangeStatusAsync(id, db, zone, notifier, a => a.Cancel(request.Reason, clock), ct)).RequireAuthorization(Policies.SchedulingManage).WithName("CancelAppointment");

        api.MapGet("/my/day", MyDayAsync).WithTags("Calendar").WithName("GetMyDay");

        return app;
    }

    /// <summary>The signed-in stylist's own appointments for a day (their phone view).</summary>
    internal static async Task<Results<Ok<MyDayResponse>, ProblemHttpResult>> MyDayAsync(
        DateOnly date, HttpContext http, AppDbContext db, SalonTimeZone zone, CancellationToken ct)
    {
        var staffId = await CurrentStaff.IdAsync(http, db, ct);
        var staff = staffId is null ? null : await db.StaffMembers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == staffId, ct);
        if (staff is null)
        {
            return NotLinked();
        }

        var (dayStart, dayEnd) = zone.DayBounds(date);
        var query = db.Appointments.Where(a => a.StaffMemberId == staff.Id && a.StartsAt < dayEnd && a.EndsAt > dayStart && a.Status != AppointmentStatus.Cancelled);
        var appointments = await AppointmentQueries.ListAsync(db, zone, query, ct);
        return TypedResults.Ok(new MyDayResponse(date, staff.Id, staff.FullName, appointments));
    }

    /// <summary>Everything the day view needs in one request: staff columns, working hours, time off and appointments.</summary>
    internal static async Task<Ok<CalendarDayResponse>> GetDayAsync(
        DateOnly date, AppDbContext db, SalonTimeZone zone, bool includeCancelled = false, CancellationToken ct = default)
    {
        var (dayStart, dayEnd) = zone.DayBounds(date);

        var query = db.Appointments.Where(a => a.StartsAt < dayEnd && a.EndsAt > dayStart);
        if (!includeCancelled)
        {
            query = query.Where(a => a.Status != AppointmentStatus.Cancelled);
        }

        var appointments = await AppointmentQueries.ListAsync(db, zone, query, ct);
        var staffWithAppointments = appointments.Select(a => a.StaffMemberId).ToHashSet();

        var staff = await db.StaffMembers.AsNoTracking()
            .Where(s => s.ArchivedAt == null || staffWithAppointments.Contains(s.Id))
            .OrderBy(s => s.FirstName).ThenBy(s => s.LastName)
            .ToListAsync(ct);
        var staffIds = staff.ConvertAll(s => s.Id);

        var timeOff = await db.TimeOff.AsNoTracking()
            .Where(t => staffIds.Contains(t.StaffMemberId) && t.StartsAt < dayEnd && t.EndsAt > dayStart)
            .ToListAsync(ct);

        TimeOnly Local(DateTimeOffset instant) =>
            instant >= dayEnd ? new TimeOnly(23, 59, 59) : TimeOnly.FromDateTime(zone.ToLocal(instant < dayStart ? dayStart : instant).DateTime);

        var columns = staff.ConvertAll(s => new CalendarStaff(
            s.Id,
            s.FullName,
            s.FirstName,
            s.CalendarColor,
            [.. WorkingTime.On(s, date, zone).Select(w => new LocalRange(Local(w.Start), Local(w.End)))],
            [.. timeOff.Where(t => t.StaffMemberId == s.Id).Select(t => new CalendarTimeOff(t.Id, Local(t.StartsAt), Local(t.EndsAt), t.Reason))]));

        return TypedResults.Ok(new CalendarDayResponse(date, zone.Zone.Id, columns, appointments));
    }

    /// <summary>Free start times per qualified staff member for a service on a day.</summary>
    internal static async Task<Results<Ok<List<StaffSlots>>, NotFound>> GetAvailabilityAsync(
        Guid serviceId, DateOnly date, AppDbContext db, SalonTimeZone zone, TimeProvider clock,
        Guid? staffMemberId = null, Guid? customerId = null, Guid? excludeAppointmentId = null, CancellationToken ct = default)
    {
        var service = await db.Services.AsNoTracking().FirstOrDefaultAsync(s => s.Id == serviceId, ct);
        if (service is null)
        {
            return TypedResults.NotFound();
        }

        var duration = service.DurationMinutes;
        if (excludeAppointmentId is { } excluded)
        {
            // Rescheduling keeps the duration that was booked.
            duration = await db.Appointments.Where(a => a.Id == excluded).Select(a => a.DurationMinutes).FirstOrDefaultAsync(ct) is var d and > 0 ? d : duration;
        }

        var (dayStart, dayEnd) = zone.DayBounds(date);
        var staff = await db.StaffMembers.AsNoTracking()
            .Where(s => s.ArchivedAt == null && s.Services.Any(x => x.ServiceId == serviceId))
            .Where(s => staffMemberId == null || s.Id == staffMemberId)
            .OrderBy(s => s.FirstName)
            .ToListAsync(ct);
        var staffIds = staff.ConvertAll(s => s.Id);

        var timeOff = await db.TimeOff.AsNoTracking()
            .Where(t => staffIds.Contains(t.StaffMemberId) && t.StartsAt < dayEnd && t.EndsAt > dayStart)
            .ToListAsync(ct);

        var busy = await db.Appointments.AsNoTracking()
            .Where(a => a.StartsAt < dayEnd && a.EndsAt > dayStart && AppointmentStatuses.Blocking.Contains(a.Status))
            .Where(a => a.Id != excludeAppointmentId)
            .Where(a => staffIds.Contains(a.StaffMemberId) || a.CustomerId == customerId)
            .Select(a => new { a.StaffMemberId, a.CustomerId, a.StartsAt, a.EndsAt })
            .ToListAsync(ct);
        var customerBusy = busy.Where(b => b.CustomerId == customerId).Select(b => new TimeInterval(b.StartsAt, b.EndsAt)).ToList();

        var now = clock.GetUtcNow();
        var result = staff.ConvertAll(s =>
        {
            var staffBusy = busy.Where(b => b.StaffMemberId == s.Id).Select(b => new TimeInterval(b.StartsAt, b.EndsAt));
            var slots = Availability.FreeSlots(s, duration, date, zone, timeOff, staffBusy.Concat(customerBusy), now);
            return new StaffSlots(s.Id, s.FullName, s.CalendarColor, [.. slots.Select(x => TimeOnly.FromDateTime(zone.ToLocal(x).DateTime))]);
        });

        return TypedResults.Ok(result);
    }

    internal static async Task<Results<Ok<AppointmentResponse>, NotFound>> GetAsync(Guid id, AppDbContext db, SalonTimeZone zone, CancellationToken ct) =>
        await AppointmentQueries.GetAsync(db, zone, id, ct) is { } appointment ? TypedResults.Ok(appointment) : TypedResults.NotFound();

    internal static async Task<Results<Created<AppointmentResponse>, ProblemHttpResult>> BookAsync(
        BookAppointmentRequest request, AppDbContext db, SalonTimeZone zone, TimeProvider clock, ICalendarNotifier notifier, CancellationToken ct)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == request.CustomerId, ct);
        var staff = await db.StaffMembers.FirstOrDefaultAsync(s => s.Id == request.StaffMemberId, ct);
        var service = await db.Services.FirstOrDefaultAsync(s => s.Id == request.ServiceId, ct);
        if (customer is null || staff is null || service is null)
        {
            return NotFoundProblem(customer is null ? "Customer" : staff is null ? "Staff member" : "Service");
        }

        var startsAt = zone.ToInstant(request.Date, request.StartTime);
        var endsAt = startsAt.AddMinutes(service.DurationMinutes);
        var timeOff = await db.TimeOff.Where(t => t.StaffMemberId == staff.Id && t.StartsAt < endsAt && t.EndsAt > startsAt).ToListAsync(ct);

        BookingRules.EnsureCanBook(customer, staff, service, startsAt, zone, timeOff, clock);
        var appointment = Appointment.Book(customer, staff, service, startsAt, request.Notes, clock);
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync(ct); // exclusion constraints reject overlaps → 409
        await notifier.ChangedAsync(startsAt);

        var response = await AppointmentQueries.GetAsync(db, zone, appointment.Id, ct);
        return TypedResults.Created($"/api/v1/appointments/{appointment.Id}", response!);
    }

    internal static async Task<Results<Ok<AppointmentResponse>, NotFound, ProblemHttpResult>> RescheduleAsync(
        Guid id, RescheduleRequest request, AppDbContext db, SalonTimeZone zone, TimeProvider clock, ICalendarNotifier notifier, CancellationToken ct)
    {
        var appointment = await db.Appointments.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (appointment is null)
        {
            return TypedResults.NotFound();
        }

        var customer = await db.Customers.FirstAsync(c => c.Id == appointment.CustomerId, ct);
        var service = await db.Services.FirstAsync(s => s.Id == appointment.ServiceId, ct);
        var staff = await db.StaffMembers.FirstOrDefaultAsync(s => s.Id == request.StaffMemberId, ct);
        if (staff is null)
        {
            return NotFoundProblem("Staff member");
        }

        var oldStart = appointment.StartsAt;
        var startsAt = zone.ToInstant(request.Date, request.StartTime);
        var endsAt = startsAt.AddMinutes(appointment.DurationMinutes);
        var timeOff = await db.TimeOff.Where(t => t.StaffMemberId == staff.Id && t.StartsAt < endsAt && t.EndsAt > startsAt).ToListAsync(ct);

        BookingRules.EnsureCanBook(customer, staff, service, startsAt, zone, timeOff, clock, appointment.DurationMinutes);
        db.ExpectVersion(appointment, request.Version);
        appointment.Reschedule(staff, startsAt, clock);
        await db.SaveChangesAsync(ct);
        await notifier.ChangedAsync(oldStart, startsAt);

        return TypedResults.Ok((await AppointmentQueries.GetAsync(db, zone, id, ct))!);
    }

    private static async Task<Results<Ok<AppointmentResponse>, NotFound, ForbidHttpResult>> ProgressAsync(
        Guid id, HttpContext http, AppDbContext db, SalonTimeZone zone, ICalendarNotifier notifier, Action<Appointment> change, CancellationToken ct)
    {
        var authorization = http.RequestServices.GetRequiredService<IAuthorizationService>();
        if (!(await authorization.AuthorizeAsync(http.User, Policies.SchedulingManage)).Succeeded)
        {
            var staffId = await CurrentStaff.IdAsync(http, db, ct);
            var owner = await db.Appointments.Where(a => a.Id == id).Select(a => (Guid?)a.StaffMemberId).FirstOrDefaultAsync(ct);
            if (owner is null)
            {
                return TypedResults.NotFound();
            }

            if (staffId is null || owner != staffId)
            {
                return TypedResults.Forbid();
            }
        }

        var result = await ChangeStatusAsync(id, db, zone, notifier, change, ct);
        return result.Result switch
        {
            Ok<AppointmentResponse> ok => ok,
            _ => TypedResults.NotFound(),
        };
    }

    /// <summary>Accepts an online request (ADR 0011) and tells the customer.</summary>
    internal static Task<Results<Ok<AppointmentResponse>, NotFound>> ConfirmAsync(
        Guid id, AppDbContext db, SalonTimeZone zone, TimeProvider clock, ICalendarNotifier notifier, IEmailOutbox outbox,
        IOptions<AppUrlOptions> urls, CancellationToken ct) =>
        DecideAsync(id, db, zone, notifier, outbox, urls.Value, confirmed: true, reason: null, a => a.Confirm(clock), ct);

    /// <summary>Turns down an online request; the slot becomes free again and the customer is told why.</summary>
    internal static Task<Results<Ok<AppointmentResponse>, NotFound>> DeclineAsync(
        Guid id, CancelRequest request, AppDbContext db, SalonTimeZone zone, TimeProvider clock, ICalendarNotifier notifier, IEmailOutbox outbox,
        IOptions<AppUrlOptions> urls, CancellationToken ct) =>
        DecideAsync(id, db, zone, notifier, outbox, urls.Value, confirmed: false, request.Reason, a => a.Decline(request.Reason, clock), ct);

    private static async Task<Results<Ok<AppointmentResponse>, NotFound>> DecideAsync(
        Guid id, AppDbContext db, SalonTimeZone zone, ICalendarNotifier notifier, IEmailOutbox outbox, AppUrlOptions urls,
        bool confirmed, string? reason, Action<Appointment> decide, CancellationToken ct)
    {
        var appointment = await db.Appointments.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (appointment is null)
        {
            return TypedResults.NotFound();
        }

        decide(appointment);
        var customer = await db.Customers.AsNoTracking().FirstAsync(c => c.Id == appointment.CustomerId, ct);
        if (customer.Email is { } email)
        {
            var staff = await db.StaffMembers.AsNoTracking().Where(s => s.Id == appointment.StaffMemberId).Select(s => s.FirstName).FirstAsync(ct);
            var salon = await db.SalonProfiles.AsNoTracking().FirstAsync(ct);
            outbox.Enqueue(EmailTemplates.BookingDecision(
                email, customer.FullName, PortalBookingEndpoints.Summary(appointment, staff, salon.Currency, zone), confirmed, reason,
                PortalBookingEndpoints.MyAppointmentsLink(urls), salon, customer.PreferredLanguage));
        }

        await db.SaveChangesAsync(ct);
        await notifier.ChangedAsync(appointment.StartsAt);
        return TypedResults.Ok((await AppointmentQueries.GetAsync(db, zone, id, ct))!);
    }

    private static ProblemHttpResult NotLinked() => TypedResults.Problem(
        "Your account is not linked to a staff member. Ask the owner to send you an invitation from your staff profile.",
        statusCode: StatusCodes.Status404NotFound,
        extensions: new Dictionary<string, object?> { ["code"] = "account.not_linked" });

    private static async Task<Results<Ok<AppointmentResponse>, NotFound>> ChangeStatusAsync(
        Guid id, AppDbContext db, SalonTimeZone zone, ICalendarNotifier notifier, Action<Appointment> change, CancellationToken ct)
    {
        var appointment = await db.Appointments.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (appointment is null)
        {
            return TypedResults.NotFound();
        }

        change(appointment);
        await db.SaveChangesAsync(ct);
        await notifier.ChangedAsync(appointment.StartsAt);
        return TypedResults.Ok((await AppointmentQueries.GetAsync(db, zone, id, ct))!);
    }

    private static ProblemHttpResult NotFoundProblem(string what) =>
        TypedResults.Problem($"{what} not found.", statusCode: StatusCodes.Status404NotFound);
}
