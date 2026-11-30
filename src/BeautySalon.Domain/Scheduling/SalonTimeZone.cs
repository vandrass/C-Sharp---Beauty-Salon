using BeautySalon.Domain.Common;

namespace BeautySalon.Domain.Scheduling;

/// <summary>
/// Converts between the salon's wall-clock time (what staff and customers see) and UTC instants (what is stored).
/// Working hours are wall-clock times, so a 09:00 start stays 09:00 across daylight-saving changes.
/// </summary>
public sealed class SalonTimeZone(TimeZoneInfo zone)
{
    public TimeZoneInfo Zone { get; } = zone ?? throw new ArgumentNullException(nameof(zone));

    public static SalonTimeZone FromId(string ianaId) => new(TimeZoneInfo.FindSystemTimeZoneById(ianaId));

    /// <summary>
    /// Local date + time → UTC instant. Rejects times that don't exist (the hour skipped when clocks go forward).
    /// Instants are always UTC; convert with <see cref="ToLocal"/> only for display.
    /// </summary>
    public DateTimeOffset ToInstant(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        if (Zone.IsInvalidTime(local))
        {
            throw new DomainException("time.invalid_local", $"{local:yyyy-MM-dd HH:mm} does not exist in the salon's time zone (clock change).");
        }

        // For ambiguous times (clocks go back) the standard-time offset is used, consistently.
        return new DateTimeOffset(local, Zone.GetUtcOffset(local)).ToUniversalTime();
    }

    public DateTimeOffset ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone);

    public DateOnly LocalDate(DateTimeOffset instant) => DateOnly.FromDateTime(ToLocal(instant).DateTime);

    /// <summary>[start, end) of a local calendar day as instants (23 or 25 hours on clock-change days).</summary>
    public (DateTimeOffset Start, DateTimeOffset End) DayBounds(DateOnly date) =>
        (ToInstantLenient(date.ToDateTime(TimeOnly.MinValue)), ToInstantLenient(date.AddDays(1).ToDateTime(TimeOnly.MinValue)));

    private DateTimeOffset ToInstantLenient(DateTime local)
    {
        while (Zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(30);
        }

        return new DateTimeOffset(local, Zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
