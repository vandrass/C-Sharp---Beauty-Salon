using BeautySalon.Domain.Common;

namespace BeautySalon.Domain.Catalog;

/// <summary>A service the salon sells, e.g. "Gel manicure" — 60 min, 120.00.</summary>
public sealed class Service : Entity
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 1000;
    public const int MinDurationMinutes = 5;
    public const int MaxDurationMinutes = 600;
    public const int DurationStepMinutes = 5;
    public const decimal MaxPrice = 100_000m;

    private Service() { } // EF Core

    private Service(string name, string? description, int durationMinutes, decimal price, DateTimeOffset now)
    {
        Name = name;
        Description = description;
        DurationMinutes = durationMinutes;
        Price = price;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int DurationMinutes { get; private set; }

    /// <summary>Price in the salon currency, before tax. Two decimal places.</summary>
    public decimal Price { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Archived services are hidden from booking but kept for history (never hard-deleted).</summary>
    public DateTimeOffset? ArchivedAt { get; private set; }

    public bool IsArchived => ArchivedAt is not null;

    public static Service Create(string name, string? description, int durationMinutes, decimal price, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var (n, d, dur, p) = Validate(name, description, durationMinutes, price);
        return new Service(n, d, dur, p, clock.GetUtcNow());
    }

    public void Update(string name, string? description, int durationMinutes, decimal price, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (IsArchived)
        {
            throw new DomainException("service.archived", "An archived service cannot be changed. Restore it first.");
        }

        (Name, Description, DurationMinutes, Price) = Validate(name, description, durationMinutes, price);
        UpdatedAt = clock.GetUtcNow();
    }

    public void Archive(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (IsArchived)
        {
            return; // idempotent
        }

        ArchivedAt = clock.GetUtcNow();
        UpdatedAt = ArchivedAt.Value;
    }

    public void Restore(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArchivedAt = null;
        UpdatedAt = clock.GetUtcNow();
    }

    private static (string Name, string? Description, int Duration, decimal Price) Validate(
        string name, string? description, int durationMinutes, decimal price)
    {
        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length == 0)
        {
            throw new DomainException("service.name_required", "Service name is required.");
        }

        if (trimmedName.Length > NameMaxLength)
        {
            throw new DomainException("service.name_too_long", $"Service name must be at most {NameMaxLength} characters.");
        }

        var trimmedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (trimmedDescription?.Length > DescriptionMaxLength)
        {
            throw new DomainException("service.description_too_long", $"Description must be at most {DescriptionMaxLength} characters.");
        }

        if (durationMinutes is < MinDurationMinutes or > MaxDurationMinutes || durationMinutes % DurationStepMinutes != 0)
        {
            throw new DomainException(
                "service.invalid_duration",
                $"Duration must be between {MinDurationMinutes} and {MaxDurationMinutes} minutes, in steps of {DurationStepMinutes}.");
        }

        if (price is < 0 or > MaxPrice)
        {
            throw new DomainException("service.invalid_price", $"Price must be between 0 and {MaxPrice}.");
        }

        if (decimal.Round(price, 2) != price)
        {
            throw new DomainException("service.invalid_price", "Price can have at most two decimal places.");
        }

        return (trimmedName, trimmedDescription, durationMinutes, price);
    }
}
