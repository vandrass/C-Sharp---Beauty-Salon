using System.ComponentModel.DataAnnotations;
using BeautySalon.Domain.Common;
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
    DateTimeOffset CreatedAt,
    bool IsAnonymized = false,
    string? PreferredLanguage = null)
{
    public static CustomerResponse From(Customer c) => new(
        c.Id, c.FirstName, c.LastName, c.FullName, c.Phone, c.Email, c.BirthDate, c.Notes,
        c.MarketingConsent, c.IsArchived, c.Version, c.CreatedAt, c.IsAnonymized, c.PreferredLanguage);
}

public sealed record SaveCustomerRequest(
    [property: Required, StringLength(Customer.NameMaxLength)] string FirstName,
    [property: Required, StringLength(Customer.NameMaxLength)] string LastName,
    [property: StringLength(30)] string? Phone,
    [property: StringLength(254)] string? Email,
    DateOnly? BirthDate,
    [property: StringLength(Customer.NotesMaxLength)] string? Notes,
    bool MarketingConsent = false,
    uint? Version = null,
    [property: StringLength(Languages.MaxLength)] string? PreferredLanguage = null)
{
    public CustomerDetails ToDetails() => new(FirstName, LastName, Phone, Email, BirthDate, Notes, MarketingConsent);
}

/// <summary>Everything the salon stores about a customer (privacy law "right of access"), as a downloadable JSON file.</summary>
public sealed record CustomerDataExport(
    DateTimeOffset ExportedAt,
    string Salon,
    CustomerResponse Customer,
    IReadOnlyList<CustomerDataAppointment> Appointments,
    IReadOnlyList<CustomerDataInvoice> Invoices);

public sealed record CustomerDataAppointment(
    DateOnly Date, TimeOnly StartTime, string Service, string StaffMember, string Status, decimal Price, string? Notes);

public sealed record CustomerDataInvoice(
    string? Number, DateOnly? IssueDate, string Status, string Currency, decimal Total, decimal Paid, decimal Refunded,
    IReadOnlyList<string> Services);
