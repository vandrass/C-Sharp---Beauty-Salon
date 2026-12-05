using BeautySalon.Domain.Catalog;
using BeautySalon.Domain.Common;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Staff;

namespace BeautySalon.Domain.Scheduling;

/// <summary>
/// One service for one customer with one staff member at a time.
/// Service name, duration and price are copied at booking time so later catalog changes don't rewrite history.
/// </summary>
public sealed class Appointment : Entity
{
    public const int NotesMaxLength = 1000;
    public const int CancelReasonMaxLength = 200;

    private Appointment() { } // EF Core

    public Guid CustomerId { get; private set; }
    public Guid StaffMemberId { get; private set; }
    public Guid ServiceId { get; private set; }

    public string ServiceName { get; private set; } = string.Empty;
    public int DurationMinutes { get; private set; }
    public decimal Price { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public AppointmentStatus Status { get; private set; }
    public string? Notes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public string? CancelReason { get; private set; }

    /// <summary>Made by the customer in the client portal (not by the front desk).</summary>
    public bool BookedOnline { get; private set; }

    /// <summary>When the "see you tomorrow" email was queued (backlog E8-7); never sent twice.</summary>
    public DateTimeOffset? ReminderSentAt { get; private set; }

    /// <summary>Books an appointment. Working-hours and time-off rules are checked by <see cref="BookingRules"/>.</summary>
    public static Appointment Book(Customer customer, StaffMember staff, Service service, DateTimeOffset startsAt, string? notes, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(staff);
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(clock);

        var now = clock.GetUtcNow();
        var appointment = new Appointment
        {
            CustomerId = customer.Id,
            StaffMemberId = staff.Id,
            ServiceId = service.Id,
            ServiceName = service.Name,
            DurationMinutes = service.DurationMinutes,
            Price = service.Price,
            StartsAt = startsAt.ToUniversalTime(),
            EndsAt = startsAt.ToUniversalTime().AddMinutes(service.DurationMinutes),
            Status = AppointmentStatus.Booked,
            Notes = Guard.OptionalText(notes, NotesMaxLength, "appointment.notes", "Notes"),
            CreatedAt = now,
            UpdatedAt = now,
        };
        return appointment;
    }

    /// <summary>
    /// The customer books in the client portal. Same rules as the front desk (<see cref="BookingRules"/>) plus the
    /// salon's online policy (<see cref="Settings.OnlineBookingPolicy"/>). With approval required the slot is held as
    /// <see cref="AppointmentStatus.Requested"/> until the salon confirms it.
    /// </summary>
    public static Appointment BookOnline(Customer customer, StaffMember staff, Service service, DateTimeOffset startsAt, bool requiresApproval, TimeProvider clock)
    {
        var appointment = Book(customer, staff, service, startsAt, null, clock);
        appointment.BookedOnline = true;
        appointment.Status = requiresApproval ? AppointmentStatus.Requested : AppointmentStatus.Booked;
        return appointment;
    }

    /// <summary>
    /// An appointment from the old app. It keeps the times that were recorded (they may differ from today's service
    /// duration) and today's service price, because the old app stored no price per visit. Past visits are imported
    /// as completed; future ones as booked. Overlaps are still rejected by the database.
    /// </summary>
    public static Appointment ImportLegacy(
        Customer customer, StaffMember staff, Service service, DateTimeOffset startsAt, DateTimeOffset endsAt, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(staff);
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(clock);

        var minutes = (int)(endsAt - startsAt).TotalMinutes;
        if (minutes <= 0)
        {
            throw new DomainException("appointment.legacy_times", "The end time must be after the start time.");
        }

        var now = clock.GetUtcNow();
        return new Appointment
        {
            CustomerId = customer.Id,
            StaffMemberId = staff.Id,
            ServiceId = service.Id,
            ServiceName = service.Name,
            DurationMinutes = minutes,
            Price = service.Price,
            StartsAt = startsAt.ToUniversalTime(),
            EndsAt = endsAt.ToUniversalTime(),
            Status = endsAt <= now ? AppointmentStatus.Completed : AppointmentStatus.Booked,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>Moves the appointment to another time and/or staff member (only while booked).</summary>
    public void Reschedule(StaffMember staff, DateTimeOffset startsAt, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(staff);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus("reschedule", AppointmentStatus.Booked);

        StaffMemberId = staff.Id;
        StartsAt = startsAt.ToUniversalTime();
        EndsAt = StartsAt.AddMinutes(DurationMinutes);
        UpdatedAt = clock.GetUtcNow();
    }

    public void UpdateNotes(string? notes, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        Notes = Guard.OptionalText(notes, NotesMaxLength, "appointment.notes", "Notes");
        UpdatedAt = clock.GetUtcNow();
    }

    /// <summary>Removes free-text that may hold personal data (customer anonymization). Allowed in any status.</summary>
    public void ErasePersonalNotes(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        Notes = null;
        CancelReason = CancelReason is null ? null : "(erased)";
        UpdatedAt = clock.GetUtcNow();
    }

    public void MarkReminderSent(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ReminderSentAt = clock.GetUtcNow();
    }

    /// <summary>The salon accepts an online request.</summary>
    public void Confirm(TimeProvider clock) => Transition("confirm", AppointmentStatus.Booked, clock, AppointmentStatus.Requested);

    /// <summary>The salon turns down an online request; the slot is freed.</summary>
    public void Decline(string? reason, TimeProvider clock)
    {
        Transition("decline", AppointmentStatus.Cancelled, clock, AppointmentStatus.Requested);
        CancelledAt = UpdatedAt;
        CancelReason = Guard.OptionalText(reason, CancelReasonMaxLength, "appointment.cancel_reason", "Reason") ?? "Declined by the salon";
    }

    public void CheckIn(TimeProvider clock) => Transition("check in", AppointmentStatus.CheckedIn, clock, AppointmentStatus.Booked);

    public void Complete(TimeProvider clock) =>
        Transition("complete", AppointmentStatus.Completed, clock, AppointmentStatus.Booked, AppointmentStatus.CheckedIn);

    public void MarkNoShow(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (clock.GetUtcNow() < StartsAt)
        {
            throw new DomainException("appointment.not_started", "A no-show can only be recorded after the start time.");
        }

        Transition("mark as no-show", AppointmentStatus.NoShow, clock, AppointmentStatus.Booked);
    }

    public void Cancel(string? reason, TimeProvider clock)
    {
        Transition("cancel", AppointmentStatus.Cancelled, clock, AppointmentStatus.Booked, AppointmentStatus.CheckedIn, AppointmentStatus.Requested);
        CancelledAt = UpdatedAt;
        CancelReason = Guard.OptionalText(reason, CancelReasonMaxLength, "appointment.cancel_reason", "Reason");
    }

    private void Transition(string action, AppointmentStatus to, TimeProvider clock, params AppointmentStatus[] allowedFrom)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus(action, allowedFrom);
        Status = to;
        UpdatedAt = clock.GetUtcNow();
    }

    private void EnsureStatus(string action, params AppointmentStatus[] allowed)
    {
        if (!allowed.Contains(Status))
        {
            throw new DomainException("appointment.invalid_status", $"Cannot {action} an appointment that is {Describe(Status)}.");
        }
    }

    private static string Describe(AppointmentStatus status) => status switch
    {
        AppointmentStatus.CheckedIn => "checked in",
        AppointmentStatus.NoShow => "marked as no-show",
        AppointmentStatus.Requested => "waiting for confirmation",
        _ => status.ToString().ToLowerInvariant(),
    };
}
