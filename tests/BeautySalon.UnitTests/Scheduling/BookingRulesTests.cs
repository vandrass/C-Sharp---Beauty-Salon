using BeautySalon.Domain.Common;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Staff;
using static BeautySalon.UnitTests.Scheduling.SchedulingFixture;

namespace BeautySalon.UnitTests.Scheduling;

public class BookingRulesTests
{
    private readonly SchedulingFixture _f = new();

    private string ErrorFor(DateTimeOffset start, IEnumerable<TimeOff>? timeOff = null, Domain.Catalog.Service? service = null) =>
        Should.Throw<DomainException>(() =>
            BookingRules.EnsureCanBook(_f.Yael, _f.Dana, service ?? _f.Manicure, start, Zone, timeOff ?? [], _f.Clock)).Code;

    [Fact]
    public void Valid_booking_passes()
    {
        Should.NotThrow(() => BookingRules.EnsureCanBook(_f.Yael, _f.Dana, _f.Manicure, At(9), Zone, [], _f.Clock));
        Should.NotThrow(() => BookingRules.EnsureCanBook(_f.Yael, _f.Dana, _f.Manicure, At(12, 15), Zone, [], _f.Clock)); // ends 13:00
    }

    [Fact]
    public void Staff_must_be_qualified() => ErrorFor(At(9), service: _f.Massage).ShouldBe("appointment.staff_not_qualified");

    [Theory]
    [InlineData(8, 30)]  // before work
    [InlineData(12, 30)] // runs into lunch
    [InlineData(16, 30)] // runs past the end of the day
    public void Must_fit_inside_working_hours(int hour, int minute) =>
        ErrorFor(At(hour, minute)).ShouldBe("appointment.outside_working_hours");

    [Fact]
    public void Start_must_be_on_a_five_minute_step() => ErrorFor(At(9, 7)).ShouldBe("appointment.invalid_start");

    [Fact]
    public void Cannot_book_in_the_past()
    {
        _f.Clock.Now = At(11);
        ErrorFor(At(10)).ShouldBe("appointment.in_past");
        Should.NotThrow(() => BookingRules.EnsureCanBook(_f.Yael, _f.Dana, _f.Manicure, At(10, 50), Zone, [], _f.Clock)); // walk-in grace
    }

    [Fact]
    public void Time_off_is_respected()
    {
        var off = TimeOff.Create(_f.Dana, At(9), At(10), null, _f.Clock);
        ErrorFor(At(9, 30), [off]).ShouldBe("appointment.staff_time_off");
    }

    [Fact]
    public void Archived_customer_cannot_be_booked()
    {
        _f.Yael.Archive(_f.Clock);
        ErrorFor(At(9)).ShouldBe("appointment.customer_archived");
    }
}
