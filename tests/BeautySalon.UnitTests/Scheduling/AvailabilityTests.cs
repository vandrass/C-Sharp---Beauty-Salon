using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Staff;
using static BeautySalon.UnitTests.Scheduling.SchedulingFixture;

namespace BeautySalon.UnitTests.Scheduling;

public class AvailabilityTests
{
    private readonly SchedulingFixture _f = new();

    private List<string> Slots(int duration, IEnumerable<TimeInterval>? busy = null, IEnumerable<TimeOff>? timeOff = null, DateTimeOffset? now = null) =>
        [.. Availability.FreeSlots(_f.Dana, duration, Sunday, Zone, timeOff ?? [], busy ?? [], now ?? _f.Clock.GetUtcNow())
            .Select(s => Zone.ToLocal(s).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture))];

    [Fact]
    public void Empty_day_offers_every_quarter_hour_that_fits_inside_each_working_period()
    {
        var slots = Slots(60);

        slots.First().ShouldBe("09:00");
        slots.ShouldContain("12:00");     // 12:00–13:00 fits the morning period
        slots.ShouldNotContain("12:15");  // would cross the lunch break
        slots.ShouldContain("14:00");
        slots.Last().ShouldBe("16:00");
        slots.Count.ShouldBe(13 + 9);     // 09:00..12:00 and 14:00..16:00 in 15-minute steps
    }

    [Fact]
    public void Busy_time_is_skipped_and_the_gap_right_after_it_is_offered()
    {
        var slots = Slots(45, busy: [Busy(9, 0, 9, 50)]);

        slots.ShouldNotContain("09:00");
        slots.ShouldNotContain("09:30");
        slots.First().ShouldBe("09:50"); // exactly when the previous client finishes
        slots.ShouldContain("10:00");
    }

    [Fact]
    public void Time_off_blocks_slots()
    {
        var timeOff = TimeOff.Create(_f.Dana, At(14), At(17), "Doctor", _f.Clock);

        var slots = Slots(45, timeOff: [timeOff]);

        slots.ShouldAllBe(s => string.CompareOrdinal(s, "13:00") < 0);
    }

    [Fact]
    public void Past_times_are_not_offered()
    {
        var slots = Slots(45, now: At(15, 10));

        slots.First().ShouldBe("15:15");
    }

    [Fact]
    public void Day_without_working_hours_has_no_slots()
    {
        Availability.FreeSlots(_f.Dana, 45, Sunday.AddDays(1), Zone, [], [], _f.Clock.GetUtcNow()).ShouldBeEmpty();
    }

    [Fact]
    public void Too_long_service_has_no_slots()
    {
        Slots(5 * 60).ShouldBeEmpty();
    }
}
