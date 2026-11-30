using System.ComponentModel.DataAnnotations;
using BeautySalon.Domain.Staff;

namespace BeautySalon.Api.Features.Staff;

/// <summary>Day is ISO-style text ("Monday") so the API reads naturally and is locale-independent.</summary>
public sealed record WorkingPeriodDto(DayOfWeek Day, TimeOnly Start, TimeOnly End);

public sealed record StaffSummaryResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string FullName,
    string? JobTitle,
    string? Phone,
    string? Email,
    string CalendarColor,
    int WeeklyMinutes,
    int ServiceCount,
    bool IsArchived,
    uint Version)
{
    public static StaffSummaryResponse From(StaffMember s) => new(
        s.Id, s.FirstName, s.LastName, s.FullName, s.JobTitle, s.Phone, s.Email, s.CalendarColor,
        s.WeeklyMinutes, s.Services.Count, s.IsArchived, s.Version);
}

public sealed record StaffResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string FullName,
    string? JobTitle,
    string? Phone,
    string? Email,
    string CalendarColor,
    IReadOnlyList<WorkingPeriodDto> WorkingHours,
    IReadOnlyList<Guid> ServiceIds,
    int WeeklyMinutes,
    bool IsArchived,
    uint Version)
{
    public static StaffResponse From(StaffMember s) => new(
        s.Id, s.FirstName, s.LastName, s.FullName, s.JobTitle, s.Phone, s.Email, s.CalendarColor,
        [.. s.WorkingHours.Select(p => new WorkingPeriodDto(p.Day, p.Start, p.End))],
        [.. s.Services.Select(x => x.ServiceId)],
        s.WeeklyMinutes, s.IsArchived, s.Version);
}

public sealed record SaveStaffRequest(
    [property: Required, StringLength(StaffMember.NameMaxLength)] string FirstName,
    [property: Required, StringLength(StaffMember.NameMaxLength)] string LastName,
    [property: StringLength(StaffMember.JobTitleMaxLength)] string? JobTitle,
    [property: StringLength(30)] string? Phone,
    [property: StringLength(254)] string? Email,
    [property: Required] string CalendarColor,
    uint? Version = null)
{
    public StaffDetails ToDetails() => new(FirstName, LastName, JobTitle, Phone, Email, CalendarColor);
}

public sealed record SetWorkingHoursRequest([property: Required] IReadOnlyList<WorkingPeriodDto> Periods, uint Version);

public sealed record SetStaffServicesRequest([property: Required] IReadOnlyList<Guid> ServiceIds, uint Version);
