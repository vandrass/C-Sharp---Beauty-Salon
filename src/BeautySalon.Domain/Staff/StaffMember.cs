using System.Text.RegularExpressions;
using BeautySalon.Domain.Common;

namespace BeautySalon.Domain.Staff;

/// <summary>Someone who performs services (stylist, nail technician, masseur...).</summary>
public sealed partial class StaffMember : Entity
{
    public const int NameMaxLength = 50;
    public const int JobTitleMaxLength = 60;
    public const int MaxPeriodsPerDay = 3;
    public const int TimeStepMinutes = 5;

    private readonly List<WorkingPeriod> _workingHours = [];
    private readonly List<StaffService> _services = [];

    private StaffMember() { } // EF Core

    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string? JobTitle { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }

    /// <summary>Colour of this person's column/appointments in the calendar, "#RRGGBB".</summary>
    public string CalendarColor { get; private set; } = "#C2185B";

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? ArchivedAt { get; private set; }

    public bool IsArchived => ArchivedAt is not null;
    public string FullName => $"{FirstName} {LastName}";

    /// <summary>Regular weekly schedule. A day can have up to <see cref="MaxPeriodsPerDay"/> periods (split shifts).</summary>
    public IReadOnlyList<WorkingPeriod> WorkingHours => _workingHours;

    /// <summary>Services this person is qualified to perform (ids from the Catalog module).</summary>
    public IReadOnlyList<StaffService> Services => _services;

    public int WeeklyMinutes => _workingHours.Sum(p => p.Minutes);

    public static StaffMember Create(StaffDetails details, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var member = new StaffMember { CreatedAt = clock.GetUtcNow() };
        member.Apply(details, clock);
        return member;
    }

    public void Update(StaffDetails details, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureActive();
        Apply(details, clock);
    }

    public void SetWorkingHours(IEnumerable<WorkingPeriod> periods, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(periods);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureActive();

        var list = periods.OrderBy(p => p.Day).ThenBy(p => p.Start).ToList();
        foreach (var period in list)
        {
            if (period.Start >= period.End)
            {
                throw new DomainException("staff.hours_invalid", $"{period.Day}: start time must be before end time.");
            }

            if (period.Start.Minute % TimeStepMinutes != 0 || period.End.Minute % TimeStepMinutes != 0
                || period.Start.Second != 0 || period.End.Second != 0)
            {
                throw new DomainException("staff.hours_invalid", $"{period.Day}: times must be in steps of {TimeStepMinutes} minutes.");
            }
        }

        foreach (var day in list.GroupBy(p => p.Day))
        {
            var dayPeriods = day.ToList();
            if (dayPeriods.Count > MaxPeriodsPerDay)
            {
                throw new DomainException("staff.hours_invalid", $"{day.Key}: at most {MaxPeriodsPerDay} periods per day.");
            }

            for (var i = 1; i < dayPeriods.Count; i++)
            {
                if (dayPeriods[i].Start < dayPeriods[i - 1].End)
                {
                    throw new DomainException("staff.hours_overlap", $"{day.Key}: working periods overlap.");
                }
            }
        }

        _workingHours.Clear();
        _workingHours.AddRange(list.Select(p => new WorkingPeriod(p.Day, p.Start, p.End)));
        UpdatedAt = clock.GetUtcNow();
    }

    /// <summary>Replaces the set of services. Existence of the ids is checked by the caller (other aggregate).</summary>
    public void SetServices(IEnumerable<Guid> serviceIds, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(serviceIds);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureActive();

        var wanted = serviceIds.Where(id => id != Guid.Empty).ToHashSet();
        _services.RemoveAll(s => !wanted.Contains(s.ServiceId));
        foreach (var id in wanted.Where(id => _services.TrueForAll(s => s.ServiceId != id)))
        {
            _services.Add(new StaffService(id));
        }

        UpdatedAt = clock.GetUtcNow();
    }

    public bool CanPerform(Guid serviceId) => _services.Exists(s => s.ServiceId == serviceId);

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
        ArchivedAt = null;
        UpdatedAt = clock.GetUtcNow();
    }

    private void EnsureActive()
    {
        if (IsArchived)
        {
            throw new DomainException("staff.archived", "An archived staff member cannot be changed. Restore them first.");
        }
    }

    private void Apply(StaffDetails details, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(details);
        FirstName = Guard.RequiredText(details.FirstName, NameMaxLength, "staff.first_name", "First name");
        LastName = Guard.RequiredText(details.LastName, NameMaxLength, "staff.last_name", "Last name");
        JobTitle = Guard.OptionalText(details.JobTitle, JobTitleMaxLength, "staff.job_title", "Job title");
        Phone = Guard.OptionalPhone(details.Phone, "staff.phone");
        Email = Guard.OptionalEmail(details.Email, "staff.email");

        var color = details.CalendarColor?.Trim() ?? string.Empty;
        if (!ColorPattern().IsMatch(color))
        {
            throw new DomainException("staff.color_invalid", "Calendar colour must look like #A1B2C3.");
        }

        CalendarColor = color.ToUpperInvariant();
        UpdatedAt = clock.GetUtcNow();
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorPattern();
}

public sealed record StaffDetails(
    string FirstName,
    string LastName,
    string? JobTitle,
    string? Phone,
    string? Email,
    string CalendarColor);

/// <summary>One continuous working period on a weekday, e.g. Tuesday 09:00–13:00.</summary>
public sealed class WorkingPeriod
{
    public WorkingPeriod(DayOfWeek day, TimeOnly start, TimeOnly end)
    {
        Day = day;
        Start = start;
        End = end;
    }

    public DayOfWeek Day { get; private set; }
    public TimeOnly Start { get; private set; }
    public TimeOnly End { get; private set; }

    public int Minutes => (int)(End - Start).TotalMinutes;
}

/// <summary>Link between a staff member and a service they can perform.</summary>
public sealed class StaffService
{
    public StaffService(Guid serviceId) => ServiceId = serviceId;

    public Guid ServiceId { get; private set; }
}
