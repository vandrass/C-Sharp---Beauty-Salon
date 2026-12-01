using BeautySalon.Domain.Common;

namespace BeautySalon.Domain.Settings;

/// <summary>
/// The owner's rules for the client portal (backlog E8-6, ADR 0011). One row per salon. The front desk is not bound by
/// these: they only apply to bookings and cancellations made by customers themselves.
/// </summary>
public sealed class OnlineBookingPolicy : Entity
{
    public const int MaxDaysAheadLimit = 365;
    public const int MaxNoticeMinutes = 7 * 24 * 60;
    public const int MaxCancellationHours = 7 * 24;

    private OnlineBookingPolicy() { } // EF Core

    /// <summary>Customers can book online at all (they can always see services and sign in).</summary>
    public bool Enabled { get; private set; }

    /// <summary>How far ahead a customer may book, in days (e.g. 60).</summary>
    public int MaxDaysAhead { get; private set; }

    /// <summary>Minimum time between booking and the appointment, in minutes (e.g. 120: no bookings for the next 2 hours).</summary>
    public int MinNoticeMinutes { get; private set; }

    /// <summary>A customer may cancel up to this many hours before the start; later they must call the salon.</summary>
    public int CancellationHours { get; private set; }

    /// <summary>Online bookings wait as "Requested" until the salon confirms them (otherwise they are booked at once).</summary>
    public bool RequiresApproval { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static OnlineBookingPolicy CreateDefault(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        return new OnlineBookingPolicy
        {
            Enabled = true,
            MaxDaysAhead = 60,
            MinNoticeMinutes = 120,
            CancellationHours = 24,
            RequiresApproval = false,
            UpdatedAt = clock.GetUtcNow(),
        };
    }

    public void Update(bool enabled, int maxDaysAhead, int minNoticeMinutes, int cancellationHours, bool requiresApproval, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (maxDaysAhead is < 1 or > MaxDaysAheadLimit)
        {
            throw new DomainException("online_booking.max_days", $"Customers can book between 1 and {MaxDaysAheadLimit} days ahead.");
        }

        if (minNoticeMinutes is < 0 or > MaxNoticeMinutes)
        {
            throw new DomainException("online_booking.min_notice", "Minimum notice must be between 0 and 7 days.");
        }

        if (cancellationHours is < 0 or > MaxCancellationHours)
        {
            throw new DomainException("online_booking.cancellation_hours", "The cancellation window must be between 0 and 168 hours.");
        }

        (Enabled, MaxDaysAhead, MinNoticeMinutes, CancellationHours, RequiresApproval) =
            (enabled, maxDaysAhead, minNoticeMinutes, cancellationHours, requiresApproval);
        UpdatedAt = clock.GetUtcNow();
    }

    /// <summary>Earliest instant a customer may book now.</summary>
    public DateTimeOffset EarliestStart(DateTimeOffset now) => now.AddMinutes(MinNoticeMinutes);

    /// <summary>Last salon-local date a customer may book, counted from today.</summary>
    public DateOnly LastBookableDate(DateOnly today) => today.AddDays(MaxDaysAhead);

    public void EnsureCanBook(DateTimeOffset startsAt, DateOnly localDate, DateOnly today, DateTimeOffset now)
    {
        if (!Enabled)
        {
            throw new DomainException("online_booking.disabled", "Online booking is closed. Please call the salon.");
        }

        if (startsAt < EarliestStart(now))
        {
            throw new DomainException("online_booking.too_soon",
                MinNoticeMinutes == 0 ? "This time has already passed." : $"Book at least {Describe(MinNoticeMinutes)} ahead, or call the salon.");
        }

        if (localDate > LastBookableDate(today))
        {
            throw new DomainException("online_booking.too_far", $"You can book up to {MaxDaysAhead} days ahead.");
        }
    }

    /// <summary>Customers cancel online only until the window closes; after that, only the salon can.</summary>
    public void EnsureCanCancel(DateTimeOffset startsAt, DateTimeOffset now)
    {
        if (startsAt - now < TimeSpan.FromHours(CancellationHours))
        {
            throw new DomainException("online_booking.cancel_too_late",
                $"Appointments can be cancelled online up to {CancellationHours} hours before. Please call the salon.");
        }
    }

    public bool CanCancel(DateTimeOffset startsAt, DateTimeOffset now) => startsAt - now >= TimeSpan.FromHours(CancellationHours);

    private static string Describe(int minutes) => minutes % 60 == 0
        ? $"{minutes / 60} hour{(minutes == 60 ? string.Empty : "s")}"
        : $"{minutes} minutes";
}
