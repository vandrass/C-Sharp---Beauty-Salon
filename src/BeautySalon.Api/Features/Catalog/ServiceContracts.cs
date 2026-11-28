using System.ComponentModel.DataAnnotations;
using BeautySalon.Domain.Catalog;

namespace BeautySalon.Api.Features.Catalog;

public sealed record ServiceResponse(
    Guid Id,
    string Name,
    string? Description,
    int DurationMinutes,
    decimal Price,
    bool IsArchived,
    uint Version,
    DateTimeOffset UpdatedAt)
{
    public static ServiceResponse From(Service s) =>
        new(s.Id, s.Name, s.Description, s.DurationMinutes, s.Price, s.IsArchived, s.Version, s.UpdatedAt);
}

/// <summary>Shape validation happens here; business rules are enforced again by the domain model.</summary>
public sealed record CreateServiceRequest(
    [property: Required, StringLength(Service.NameMaxLength)] string Name,
    [property: StringLength(Service.DescriptionMaxLength)] string? Description,
    [property: Range(Service.MinDurationMinutes, Service.MaxDurationMinutes)] int DurationMinutes,
    [property: Range(typeof(decimal), "0", "100000")] decimal Price);

public sealed record UpdateServiceRequest(
    [property: Required, StringLength(Service.NameMaxLength)] string Name,
    [property: StringLength(Service.DescriptionMaxLength)] string? Description,
    [property: Range(Service.MinDurationMinutes, Service.MaxDurationMinutes)] int DurationMinutes,
    [property: Range(typeof(decimal), "0", "100000")] decimal Price,
    uint Version);
