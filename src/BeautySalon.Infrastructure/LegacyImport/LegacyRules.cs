using BeautySalon.Domain.Catalog;
using BeautySalon.Domain.Common;
using BeautySalon.Domain.Reporting;

namespace BeautySalon.Infrastructure.LegacyImport;

/// <summary>How old values become new ones (pure functions, unit tested; see ADR 0010 and MODERNIZATION_PLAN §6).</summary>
public static class LegacyRules
{
    /// <summary>Calendar colours given to imported staff in order (the same palette the staff dialog offers).</summary>
    public static readonly IReadOnlyList<string> StaffColors =
        ["#C2185B", "#1976D2", "#388E3C", "#7B1FA2", "#F57C00", "#00838F", "#5D4037", "#455A64"];

    /// <summary>
    /// The old app wrote receipt times with the format "yyyy-MM-dd HH:MM", where MM is the <em>month</em>, so the
    /// stored minutes are the month number. Only the hour is real: minutes become :00.
    /// </summary>
    public static DateTime FixReceiptTime(DateTime recorded) =>
        new(recorded.Year, recorded.Month, recorded.Day, recorded.Hour, 0, 0, DateTimeKind.Unspecified);

    /// <summary>Durations must be whole 5-minute steps in the new app; odd legacy values are rounded up.</summary>
    public static int Duration(int legacyMinutes)
    {
        var step = Service.DurationStepMinutes;
        var rounded = (int)Math.Ceiling(Math.Max(legacyMinutes, 1) / (double)step) * step;
        return Math.Clamp(rounded, Service.MinDurationMinutes, Service.MaxDurationMinutes);
    }

    /// <summary>The old app had separate address columns; the new one keeps the address as a note.</summary>
    public static string? AddressNote(string street, int house, int apartment, string city)
    {
        var line = string.Join(' ', new[] { street, house > 0 ? house.ToString(System.Globalization.CultureInfo.InvariantCulture) : null }
            .Where(p => !string.IsNullOrWhiteSpace(p)));
        if (apartment > 0 && line.Length > 0)
        {
            line += $"/{apartment}";
        }

        var full = string.Join(", ", new[] { line, city }.Where(p => !string.IsNullOrWhiteSpace(p)));
        return full.Length == 0 ? null : $"Address (from the old app): {full}";
    }

    /// <summary>
    /// The old app stored only a receipt's total (VAT included). Lines are rebuilt from the services on the receipt:
    /// each list price plus VAT, scaled so they add up to the stored total exactly.
    /// </summary>
    public static decimal[] ReceiptLineAmounts(decimal total, IReadOnlyList<decimal> listPrices, decimal vatPercent) =>
        Revenue.Allocate(Money.Round(total), [.. listPrices.Select(p => p * (100m + vatPercent) / 100m)]);

    /// <summary>How far apart a receipt and its visit may be: the old app often recorded payment a day before or after.</summary>
    public const int ReceiptVisitMaxDays = 7;

    /// <summary>
    /// The old app didn't link receipt lines to visits. A line belongs to the same customer's visit for the same
    /// service closest in date (within <see cref="ReceiptVisitMaxDays"/>), which gives the line its staff member.
    /// </summary>
    public static LegacyVisit? VisitForReceiptLine(IEnumerable<LegacyVisit> visits, int customerId, int serviceId, DateOnly receiptDate) =>
        visits
            .Where(v => v.CustomerId == customerId && v.ServiceId == serviceId)
            .Select(v => (Visit: v, Days: Math.Abs(v.Date.DayNumber - receiptDate.DayNumber)))
            .Where(x => x.Days <= ReceiptVisitMaxDays)
            .OrderBy(x => x.Days).ThenBy(x => x.Visit.Date).ThenBy(x => x.Visit.Start)
            .Select(x => x.Visit)
            .FirstOrDefault();
}
