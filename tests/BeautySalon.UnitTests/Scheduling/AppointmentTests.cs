using BeautySalon.Domain.Common;
using BeautySalon.Domain.Scheduling;
using static BeautySalon.UnitTests.Scheduling.SchedulingFixture;

namespace BeautySalon.UnitTests.Scheduling;

public class AppointmentTests
{
    private readonly SchedulingFixture _f = new();

    private Appointment Book() => Appointment.Book(_f.Yael, _f.Dana, _f.Manicure, At(10), "First visit", _f.Clock);

    [Fact]
    public void Booking_snapshots_the_service()
    {
        var appointment = Book();

        appointment.Status.ShouldBe(AppointmentStatus.Booked);
        appointment.ServiceName.ShouldBe("Manicure");
        appointment.Price.ShouldBe(90m);
        appointment.EndsAt.ShouldBe(At(10, 45));

        _f.Manicure.Update("Luxury manicure", null, 60, 120m, _f.Clock);
        appointment.ServiceName.ShouldBe("Manicure");
        appointment.Price.ShouldBe(90m);
    }

    [Fact]
    public void Happy_path_check_in_then_complete()
    {
        var appointment = Book();
        appointment.CheckIn(_f.Clock);
        appointment.Complete(_f.Clock);
        appointment.Status.ShouldBe(AppointmentStatus.Completed);
    }

    [Fact]
    public void Completed_appointment_cannot_be_cancelled_or_moved()
    {
        var appointment = Book();
        appointment.Complete(_f.Clock);

        Should.Throw<DomainException>(() => appointment.Cancel(null, _f.Clock)).Code.ShouldBe("appointment.invalid_status");
        Should.Throw<DomainException>(() => appointment.Reschedule(_f.Dana, At(11), _f.Clock)).Code.ShouldBe("appointment.invalid_status");
    }

    [Fact]
    public void Cancel_records_reason_and_time()
    {
        var appointment = Book();
        appointment.Cancel("Customer is sick", _f.Clock);

        appointment.Status.ShouldBe(AppointmentStatus.Cancelled);
        appointment.CancelReason.ShouldBe("Customer is sick");
        appointment.CancelledAt.ShouldBe(_f.Clock.Now);
        appointment.Status.IsBlocking().ShouldBeFalse();
    }

    [Fact]
    public void No_show_only_after_the_start_time()
    {
        var appointment = Book();
        Should.Throw<DomainException>(() => appointment.MarkNoShow(_f.Clock)).Code.ShouldBe("appointment.not_started");

        _f.Clock.Now = At(10, 20);
        appointment.MarkNoShow(_f.Clock);
        appointment.Status.ShouldBe(AppointmentStatus.NoShow);
    }

    [Fact]
    public void Reschedule_keeps_the_duration()
    {
        var appointment = Book();
        appointment.Reschedule(_f.Dana, At(14, 30), _f.Clock);

        appointment.StartsAt.ShouldBe(At(14, 30));
        appointment.EndsAt.ShouldBe(At(15, 15));
    }
}
