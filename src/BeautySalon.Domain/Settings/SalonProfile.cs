using System.Text.RegularExpressions;
using BeautySalon.Domain.Common;

namespace BeautySalon.Domain.Settings;

/// <summary>The salon's own details, printed on receipts. There is exactly one profile.</summary>
public sealed partial class SalonProfile : Entity
{
    public const int NameMaxLength = 100;
    public const int AddressMaxLength = 200;
    public const int BusinessIdMaxLength = 30;
    public const int FooterMaxLength = 500;

    private SalonProfile() { } // EF Core

    public string Name { get; private set; } = string.Empty;
    public string? Address { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }

    /// <summary>Tax / business registration number (e.g. Israeli "osek murshe" number).</summary>
    public string? BusinessId { get; private set; }

    /// <summary>ISO 4217 code, e.g. "ILS". Changing it does not convert existing prices.</summary>
    public string Currency { get; private set; } = "ILS";

    /// <summary>True when catalog prices already include VAT (consumer prices in Israel and the EU).</summary>
    public bool PricesIncludeTax { get; private set; } = true;

    public string? ReceiptFooter { get; private set; }

    /// <summary>Language of emails to people without a preference of their own, such as staff invitations (ADR 0013).</summary>
    public string Language { get; private set; } = Languages.Default;
    public DateTimeOffset UpdatedAt { get; private set; }

    public static SalonProfile Create(SalonProfileDetails details, TimeProvider clock)
    {
        var profile = new SalonProfile();
        profile.Update(details, clock);
        return profile;
    }

    public void Update(SalonProfileDetails details, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(clock);

        Name = Guard.RequiredText(details.Name, NameMaxLength, "salon.name", "Salon name");
        Address = Guard.OptionalText(details.Address, AddressMaxLength, "salon.address", "Address");
        Phone = Guard.OptionalPhone(details.Phone, "salon.phone");
        Email = Guard.OptionalEmail(details.Email, "salon.email");
        BusinessId = Guard.OptionalText(details.BusinessId, BusinessIdMaxLength, "salon.business_id", "Business ID");
        ReceiptFooter = Guard.OptionalText(details.ReceiptFooter, FooterMaxLength, "salon.footer", "Receipt footer");

        var currency = details.Currency?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!CurrencyPattern().IsMatch(currency))
        {
            throw new DomainException("salon.currency_invalid", "Currency must be a 3-letter ISO code, e.g. ILS or EUR.");
        }

        Currency = currency;
        PricesIncludeTax = details.PricesIncludeTax;
        Language = Languages.Required(details.Language);
        UpdatedAt = clock.GetUtcNow();
    }

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex CurrencyPattern();
}

public sealed record SalonProfileDetails(
    string Name,
    string? Address,
    string? Phone,
    string? Email,
    string? BusinessId,
    string Currency,
    bool PricesIncludeTax,
    string? ReceiptFooter,
    string Language = Languages.Default);
