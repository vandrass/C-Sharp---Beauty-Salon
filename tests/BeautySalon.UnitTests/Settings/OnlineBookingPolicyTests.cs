using BeautySalon.Domain.Common;
using BeautySalon.Domain.Settings;

namespace BeautySalon.UnitTests.Settings;

public class OnlineBookingPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 1);
    private readonly FixedClock _clock = new(Now);

    private OnlineBookingPolicy Policy(bool enabled = true, int days = 30, int notice = 120, int cancel = 24, bool approval = false)
    {
        var policy = OnlineBookingPolicy.CreateDefault(_clock);
        policy.Update(enabled, days, notice, cancel, approval, _clock);
        return policy;
    }

    [Fact]
    public void Defaults_are_sensible()
    {
        var p = OnlineBookingPolicy.CreateDefault(_clock);
        (p.Enabled, p.MaxDaysAhead, p.MinNoticeMinutes, p.CancellationHours, p.RequiresApproval).ShouldBe((true, 60, 120, 24, false));
    }

    [Fact]
    public void Booking_needs_minimum_notice_and_stays_within_the_window()
    {
        var p = Policy();
        p.EnsureCanBook(Now.AddHours(3), Today, Today, Now); // fine

        Should.Throw<DomainException>(() => p.EnsureCanBook(Now.AddMinutes(90), Today, Today, Now)).Code.ShouldBe("online_booking.too_soon");
        Should.Throw<DomainException>(() => p.EnsureCanBook(Now.AddDays(31), Today.AddDays(31), Today, Now)).Code.ShouldBe("online_booking.too_far");
        Should.Throw<DomainException>(() => Policy(enabled: false).EnsureCanBook(Now.AddDays(1), Today.AddDays(1), Today, Now))
            .Code.ShouldBe("online_booking.disabled");
    }

    [Fact]
    public void Cancelling_online_closes_before_the_appointment()
    {
        var p = Policy(cancel: 24);
        p.CanCancel(Now.AddHours(25), Now).ShouldBeTrue();
        p.CanCancel(Now.AddHours(23), Now).ShouldBeFalse();
        Should.Throw<DomainException>(() => p.EnsureCanCancel(Now.AddHours(23), Now)).Code.ShouldBe("online_booking.cancel_too_late");
    }

    [Theory]
    [InlineData(0, 120, 24, "online_booking.max_days")]
    [InlineData(366, 120, 24, "online_booking.max_days")]
    [InlineData(30, -1, 24, "online_booking.min_notice")]
    [InlineData(30, 120, 169, "online_booking.cancellation_hours")]
    public void Invalid_values_are_rejected(int days, int notice, int cancel, string code) =>
        Should.Throw<DomainException>(() => Policy(days: days, notice: notice, cancel: cancel)).Code.ShouldBe(code);
}
