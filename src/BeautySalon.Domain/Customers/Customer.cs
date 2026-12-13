using BeautySalon.Domain.Common;

namespace BeautySalon.Domain.Customers;

/// <summary>A salon client. Archived instead of deleted so visit and payment history stays intact.</summary>
public sealed class Customer : Entity
{
    public const int NameMaxLength = 50;
    public const int NotesMaxLength = 2000;

    private Customer() { } // EF Core

    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public DateOnly? BirthDate { get; private set; }
    public string? Notes { get; private set; }

    /// <summary>Customer agreed to receive marketing messages (privacy law: opt-in, never assumed).</summary>
    public bool MarketingConsent { get; private set; }

    /// <summary>Language for emails to this customer; null means the salon's language (ADR 0013).</summary>
    public string? PreferredLanguage { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? ArchivedAt { get; private set; }

    /// <summary>Set when personal data was erased on request (privacy law). The record stays for visit and invoice history.</summary>
    public DateTimeOffset? AnonymizedAt { get; private set; }

    public bool IsArchived => ArchivedAt is not null;
    public bool IsAnonymized => AnonymizedAt is not null;
    public string FullName => $"{FirstName} {LastName}";

    public static Customer Create(CustomerDetails details, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var customer = new Customer { CreatedAt = clock.GetUtcNow() };
        customer.Apply(details, clock);
        return customer;
    }

    public void Update(CustomerDetails details, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureNotAnonymized();
        if (IsArchived)
        {
            throw new DomainException("customer.archived", "An archived customer cannot be changed. Restore them first.");
        }

        Apply(details, clock);
    }

    /// <summary>
    /// Erases personal data on the customer's request ("right to be forgotten"). Irreversible. The record is kept,
    /// archived, so past appointments and invoices still add up; invoices keep the name they were issued with because
    /// tax law requires it.
    /// </summary>
    public void Anonymize(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureNotAnonymized();
        var now = clock.GetUtcNow();
        FirstName = "Anonymized";
        LastName = "customer";
        Phone = null;
        Email = null;
        BirthDate = null;
        Notes = null;
        MarketingConsent = false;
        PreferredLanguage = null;
        ArchivedAt ??= now;
        AnonymizedAt = now;
        UpdatedAt = now;
    }

    private void EnsureNotAnonymized()
    {
        if (IsAnonymized)
        {
            throw new DomainException("customer.anonymized", "This customer's personal data was erased; the record can't be changed.");
        }
    }

    /// <summary>Set by the salon, or by the customer when they pick a language in the client portal.</summary>
    public void SetPreferredLanguage(string? language, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureNotAnonymized();
        var code = Languages.Optional(language);
        if (code == PreferredLanguage)
        {
            return;
        }

        PreferredLanguage = code;
        UpdatedAt = clock.GetUtcNow();
    }

    public void Archive(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (IsArchived)
        {
            return;
        }

        ArchivedAt = clock.GetUtcNow();
        UpdatedAt = ArchivedAt.Value;
    }

    public void Restore(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureNotAnonymized();
        ArchivedAt = null;
        UpdatedAt = clock.GetUtcNow();
    }

    private void Apply(CustomerDetails details, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(details);
        var now = clock.GetUtcNow();

        FirstName = Guard.RequiredText(details.FirstName, NameMaxLength, "customer.first_name", "First name");
        LastName = Guard.RequiredText(details.LastName, NameMaxLength, "customer.last_name", "Last name");
        Phone = Guard.OptionalPhone(details.Phone, "customer.phone");
        Email = Guard.OptionalEmail(details.Email, "customer.email");
        Notes = Guard.OptionalText(details.Notes, NotesMaxLength, "customer.notes", "Notes");

        if (Phone is null && Email is null)
        {
            throw new DomainException("customer.contact_required", "Enter a phone number or an email address.");
        }

        if (details.BirthDate is { } birth)
        {
            var today = DateOnly.FromDateTime(now.UtcDateTime);
            if (birth > today || birth < today.AddYears(-120))
            {
                throw new DomainException("customer.birth_date_invalid", "Birth date is not valid.");
            }
        }

        BirthDate = details.BirthDate;
        MarketingConsent = details.MarketingConsent;
        UpdatedAt = now;
    }
}

/// <summary>Editable customer fields (input to <see cref="Customer.Create"/> and <see cref="Customer.Update"/>).</summary>
public sealed record CustomerDetails(
    string FirstName,
    string LastName,
    string? Phone,
    string? Email,
    DateOnly? BirthDate,
    string? Notes,
    bool MarketingConsent);
