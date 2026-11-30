using BeautySalon.Domain.Common;
using BeautySalon.Domain.Staff;

namespace BeautySalon.UnitTests.Staff;

public class StaffMemberTests
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 3, 10, 8, 0, 0, TimeSpan.Zero));

    private StaffMember NewMember(string color = "#c2185b") =>
        StaffMember.Create(new StaffDetails("Dana", "Levi", "Nail technician", null, "dana@salon.local", color), _clock);

    private static WorkingPeriod P(DayOfWeek day, int startHour, int startMinute, int endHour, int endMinute = 0) =>
        new(day, new TimeOnly(startHour, startMinute), new TimeOnly(endHour, endMinute));

    [Fact]
    public void Calendar_color_is_validated_and_normalized()
    {
        NewMember().CalendarColor.ShouldBe("#C2185B");
        Should.Throw<DomainException>(() => NewMember("red")).Code.ShouldBe("staff.color_invalid");
    }

    [Fact]
    public void Working_hours_support_split_shifts_and_count_weekly_minutes()
    {
        var member = NewMember();

        member.SetWorkingHours(
        [
            P(DayOfWeek.Sunday, 14, 0, 18),
            P(DayOfWeek.Sunday, 9, 0, 13),
            P(DayOfWeek.Monday, 9, 30, 17, 30),
        ], _clock);

        member.WorkingHours.Count.ShouldBe(3);
        member.WorkingHours[0].Start.ShouldBe(new TimeOnly(9, 0)); // sorted by day, then start
        member.WeeklyMinutes.ShouldBe((4 + 4 + 8) * 60);
    }

    [Fact]
    public void Overlapping_periods_are_rejected()
    {
        Should.Throw<DomainException>(() => NewMember().SetWorkingHours(
            [P(DayOfWeek.Sunday, 9, 0, 13), P(DayOfWeek.Sunday, 12, 0, 16)], _clock))
            .Code.ShouldBe("staff.hours_overlap");
    }

    [Fact]
    public void Back_to_back_periods_are_allowed()
    {
        var member = NewMember();
        member.SetWorkingHours([P(DayOfWeek.Sunday, 9, 0, 13), P(DayOfWeek.Sunday, 13, 0, 16)], _clock);
        member.WeeklyMinutes.ShouldBe(7 * 60);
    }

    [Theory]
    [InlineData(10, 0, 9, 0)]  // end before start
    [InlineData(10, 0, 10, 0)] // empty
    [InlineData(9, 7, 12, 0)]  // not a 5-minute step
    public void Invalid_periods_are_rejected(int sh, int sm, int eh, int em)
    {
        Should.Throw<DomainException>(() => NewMember().SetWorkingHours([P(DayOfWeek.Monday, sh, sm, eh, em)], _clock))
            .Code.ShouldBe("staff.hours_invalid");
    }

    [Fact]
    public void At_most_three_periods_per_day()
    {
        Should.Throw<DomainException>(() => NewMember().SetWorkingHours(
            [P(DayOfWeek.Monday, 8, 0, 9), P(DayOfWeek.Monday, 10, 0, 11), P(DayOfWeek.Monday, 12, 0, 13), P(DayOfWeek.Monday, 14, 0, 15)],
            _clock)).Code.ShouldBe("staff.hours_invalid");
    }

    [Fact]
    public void Services_are_replaced_as_a_set()
    {
        var member = NewMember();
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();

        member.SetServices([a, b, b], _clock);
        member.Services.Count.ShouldBe(2);

        member.SetServices([b, c], _clock);
        member.CanPerform(a).ShouldBeFalse();
        member.CanPerform(b).ShouldBeTrue();
        member.CanPerform(c).ShouldBeTrue();
    }

    [Fact]
    public void Archived_member_cannot_change_schedule()
    {
        var member = NewMember();
        member.Archive(_clock);

        Should.Throw<DomainException>(() => member.SetWorkingHours([], _clock)).Code.ShouldBe("staff.archived");
    }
}
