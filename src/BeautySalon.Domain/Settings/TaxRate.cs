using BeautySalon.Domain.Common;

namespace BeautySalon.Domain.Settings;

/// <summary>
/// VAT rate valid from a date until the next rate starts. Rates are never edited, only added, so an invoice
/// issued in 2024 keeps 17% even after the 2025 change to 18%.
/// </summary>
public sealed class TaxRate : Entity
{
    public const decimal MaxPercent = 50m;

    private TaxRate() { } // EF Core

    /// <summary>Percent, e.g. 18.00.</summary>
    public decimal Percent { get; private set; }

    public DateOnly ValidFrom { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static TaxRate Create(decimal percent, DateOnly validFrom, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (percent is < 0 or > MaxPercent || decimal.Round(percent, 2) != percent)
        {
            throw new DomainException("tax.invalid_rate", $"VAT must be between 0 and {MaxPercent}% with at most two decimals.");
        }

        return new TaxRate { Percent = percent, ValidFrom = validFrom, CreatedAt = clock.GetUtcNow() };
    }

    /// <summary>The rate in force on <paramref name="date"/>; throws if none is configured.</summary>
    public static TaxRate For(DateOnly date, IEnumerable<TaxRate> rates)
    {
        ArgumentNullException.ThrowIfNull(rates);
        return rates.Where(r => r.ValidFrom <= date).MaxBy(r => r.ValidFrom)
            ?? throw new DomainException("tax.no_rate", $"No VAT rate is configured for {date:yyyy-MM-dd}. Add one in Settings.");
    }
}
