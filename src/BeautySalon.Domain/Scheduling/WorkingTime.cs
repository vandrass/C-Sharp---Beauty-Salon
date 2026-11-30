using BeautySalon.Domain.Staff;

namespace BeautySalon.Domain.Scheduling;

public static class WorkingTime
{
    /// <summary>The staff member's working periods on a local date, as instants.</summary>
    public static IReadOnlyList<TimeInterval> On(StaffMember staff, DateOnly date, SalonTimeZone zone)
    {
        ArgumentNullException.ThrowIfNull(staff);
        ArgumentNullException.ThrowIfNull(zone);

        var result = new List<TimeInterval>();
        foreach (var period in staff.WorkingHours.Where(p => p.Day == date.DayOfWeek))
        {
            var start = date.ToDateTime(period.Start);
            var end = date.ToDateTime(period.End);
            if (zone.Zone.IsInvalidTime(start) || zone.Zone.IsInvalidTime(end))
            {
                continue; // a period inside the skipped DST hour cannot be worked that day
            }

            result.Add(new TimeInterval(zone.ToInstant(date, period.Start), zone.ToInstant(date, period.End)));
        }

        return result;
    }
}
