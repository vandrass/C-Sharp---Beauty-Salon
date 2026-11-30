using BeautySalon.Domain.Common;
using BeautySalon.Domain.Scheduling;

namespace BeautySalon.UnitTests.Scheduling;

public class SalonTimeZoneTests
{
    private static readonly SalonTimeZone Zone = SalonTimeZone.FromId("Asia/Jerusalem");

    [Fact]
    public void Winter_and_summer_offsets_are_applied()
    {
        var winter = Zone.ToInstant(new DateOnly(2026, 12, 6), new TimeOnly(9, 0));
        var summer = Zone.ToInstant(new DateOnly(2026, 7, 5), new TimeOnly(9, 0));

        winter.Offset.ShouldBe(TimeSpan.Zero); // instants are stored as UTC
        winter.UtcDateTime.Hour.ShouldBe(7);
        summer.UtcDateTime.Hour.ShouldBe(6);
        Zone.ToLocal(winter).Offset.ShouldBe(TimeSpan.FromHours(2));
        Zone.ToLocal(summer).Hour.ShouldBe(9);
    }

    [Fact]
    public void Time_skipped_by_the_clock_change_is_rejected()
    {
        // Find the spring-forward gap in 2027 instead of hard-coding the date.
        var day = new DateOnly(2027, 3, 1);
        while (!Zone.Zone.IsInvalidTime(day.ToDateTime(new TimeOnly(2, 30))))
        {
            day = day.AddDays(1);
        }

        Should.Throw<DomainException>(() => Zone.ToInstant(day, new TimeOnly(2, 30))).Code.ShouldBe("time.invalid_local");
        var (start, end) = Zone.DayBounds(day);
        (end - start).ShouldBe(TimeSpan.FromHours(23));
    }

    [Fact]
    public void Local_date_of_an_instant_uses_the_salon_zone()
    {
        var lateEvening = new DateTimeOffset(2026, 12, 6, 23, 30, 0, TimeSpan.Zero); // 01:30 next day in Israel
        Zone.LocalDate(lateEvening).ShouldBe(new DateOnly(2026, 12, 7));
    }
}
