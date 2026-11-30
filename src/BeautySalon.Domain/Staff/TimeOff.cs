using BeautySalon.Domain.Common;

namespace BeautySalon.Domain.Staff;

/// <summary>A period when a staff member is unavailable (vacation, sick leave, appointment...).</summary>
public sealed class TimeOff : Entity
{
    public const int ReasonMaxLength = 200;
    public static readonly TimeSpan MaxLength = TimeSpan.FromDays(366);

    private TimeOff() { } // EF Core

    public Guid StaffMemberId { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public string? Reason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static TimeOff Create(StaffMember member, DateTimeOffset startsAt, DateTimeOffset endsAt, string? reason, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(clock);

        if (member.IsArchived)
        {
            throw new DomainException("staff.archived", "An archived staff member cannot get time off.");
        }

        if (startsAt >= endsAt)
        {
            throw new DomainException("time_off.invalid_range", "Time off must end after it starts.");
        }

        if (endsAt - startsAt > MaxLength)
        {
            throw new DomainException("time_off.too_long", "Time off can be at most one year at a time.");
        }

        return new TimeOff
        {
            StaffMemberId = member.Id,
            StartsAt = startsAt.ToUniversalTime(),
            EndsAt = endsAt.ToUniversalTime(),
            Reason = Guard.OptionalText(reason, ReasonMaxLength, "time_off.reason", "Reason"),
            CreatedAt = clock.GetUtcNow(),
        };
    }

    public bool Overlaps(DateTimeOffset start, DateTimeOffset end) => StartsAt < end && start < EndsAt;
}
