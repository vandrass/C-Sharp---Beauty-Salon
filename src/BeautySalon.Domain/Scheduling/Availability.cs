using BeautySalon.Domain.Staff;

namespace BeautySalon.Domain.Scheduling;

/// <summary>Computes bookable start times for one staff member on one day.</summary>
public static class Availability
{
    public const int DefaultStepMinutes = 15;

    /// <param name="busy">Blocking appointments of this staff member (and, optionally, of the customer).</param>
    public static IReadOnlyList<DateTimeOffset> FreeSlots(
        StaffMember staff,
        int durationMinutes,
        DateOnly date,
        SalonTimeZone zone,
        IEnumerable<TimeOff> timeOff,
        IEnumerable<TimeInterval> busy,
        DateTimeOffset now,
        int stepMinutes = DefaultStepMinutes)
    {
        ArgumentNullException.ThrowIfNull(staff);
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationMinutes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stepMinutes);

        var blocked = busy
            .Concat(timeOff.Where(t => t.StaffMemberId == staff.Id).Select(t => new TimeInterval(t.StartsAt, t.EndsAt)))
            .ToList();
        var duration = TimeSpan.FromMinutes(durationMinutes);
        var slots = new SortedSet<DateTimeOffset>();

        foreach (var working in WorkingTime.On(staff, date, zone))
        {
            foreach (var free in working.Subtract(blocked))
            {
                // Offer the exact start of each gap (book right after the previous client)...
                TryAdd(free.Start);

                // ...and every step on the clock grid (09:00, 09:15, ...).
                var local = zone.ToLocal(free.Start);
                var minutesPastGrid = ((local.Hour * 60) + local.Minute) % stepMinutes;
                var candidate = free.Start.AddMinutes(minutesPastGrid == 0 ? 0 : stepMinutes - minutesPastGrid)
                    .AddSeconds(-local.Second);
                for (; candidate + duration <= free.End; candidate = candidate.AddMinutes(stepMinutes))
                {
                    TryAdd(candidate);
                }

                void TryAdd(DateTimeOffset start)
                {
                    if (start + duration <= free.End && start >= now)
                    {
                        slots.Add(start);
                    }
                }
            }
        }

        return [.. slots];
    }
}
