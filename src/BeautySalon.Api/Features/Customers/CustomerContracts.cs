using System.ComponentModel.DataAnnotations;
using BeautySalon.Domain.Customers;

namespace BeautySalon.Api.Features.Customers;

public sealed record CustomerResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string FullName,
    string? Phone,
    string? Email,
    DateOnly? BirthDate,
    string? Notes,
    bool MarketingConsent,
    bool IsArchived,
    uint Version,
    DateTimeOffset CreatedAt)
{
    public static CustomerResponse From(Customer c) => new(
        c.Id, c.FirstName, c.LastName, c.FullName, c.Phone, c.Email, c.BirthDate, c.Notes,
        c.MarketingConsent, c.IsArchived, c.Version, c.CreatedAt);
}

public sealed record SaveCustomerRequest(
    [property: Required, StringLength(Customer.NameMaxLength)] string FirstName,
    [property: Required, StringLength(Customer.NameMaxLength)] string LastName,
    [property: StringLength(30)] string? Phone,
    [property: StringLength(254)] string? Email,
    DateOnly? BirthDate,
    [property: StringLength(Customer.NotesMaxLength)] string? Notes,
    bool MarketingConsent = false,
    uint? Version = null)
{
    public CustomerDetails ToDetails() => new(FirstName, LastName, Phone, Email, BirthDate, Notes, MarketingConsent);
}
