using BeautySalon.Domain.Catalog;
using BeautySalon.Domain.Common;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Staff;

namespace BeautySalon.Domain.Scheduling;

/// <summary>
/// Rules that span several aggregates (customer, staff, service, time off) and must hold for every booking or reschedule.
/// Overlap with other appointments is enforced by the database (exclusion constraints), which is race-free.
/// </summary>
public static class BookingRules
{
    /// <summary>A receptionist may record an appointment that started a few minutes ago (walk-in).</summary>
    public static readonly TimeSpan PastGrace = TimeSpan.FromMinutes(15);

    public const int StartStepMinutes = 5;

    /// <param name="durationMinutes">
    /// For a reschedule: the duration snapshotted at booking time. The service may since have been changed or archived,
    /// which must not block moving an existing appointment.
    /// </param>
    public static void EnsureCanBook(
        Customer customer,
        StaffMember staff,
        Service service,
        DateTimeOffset startsAt,
        SalonTimeZone zone,
        IEnumerable<TimeOff> staffTimeOff,
        TimeProvider clock,
        int? durationMinutes = null)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(staff);
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(staffTimeOff);
        ArgumentNullException.ThrowIfNull(clock);

        if (customer.IsArchived)
        {
            throw new DomainException("appointment.customer_archived", "This customer is archived.");
        }

        if (staff.IsArchived)
        {
            throw new DomainException("appointment.staff_archived", $"{staff.FullName} is archived.");
        }

        var isReschedule = durationMinutes is not null;
        if (service.IsArchived && !isReschedule)
        {
            throw new DomainException("appointment.service_archived", $"\"{service.Name}\" is archived.");
        }

        if (!staff.CanPerform(service.Id))
        {
            throw new DomainException("appointment.staff_not_qualified", $"{staff.FullName} does not perform \"{service.Name}\".");
        }

        var local = zone.ToLocal(startsAt);
        if (local.Minute % StartStepMinutes != 0 || local.Second != 0)
        {
            throw new DomainException("appointment.invalid_start", $"Start time must be in steps of {StartStepMinutes} minutes.");
        }

        if (startsAt < clock.GetUtcNow() - PastGrace)
        {
            throw new DomainException("appointment.in_past", "This time has already passed.");
        }

        var slot = new TimeInterval(startsAt, startsAt.AddMinutes(durationMinutes ?? service.DurationMinutes));
        var date = DateOnly.FromDateTime(local.DateTime);
        if (!WorkingTime.On(staff, date, zone).Any(w => w.Contains(slot)))
        {
            throw new DomainException("appointment.outside_working_hours", $"{staff.FullName} is not working at that time.");
        }

        if (staffTimeOff.Any(t => t.StaffMemberId == staff.Id && t.Overlaps(slot.Start, slot.End)))
        {
            throw new DomainException("appointment.staff_time_off", $"{staff.FullName} is off at that time.");
        }
    }
}
