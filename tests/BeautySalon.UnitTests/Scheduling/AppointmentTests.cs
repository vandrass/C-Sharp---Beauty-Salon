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

    [Fact]
    public void Legacy_appointment_keeps_recorded_times_and_is_completed_when_past()
    {
        _f.Clock.Now = At(18);
        var past = Appointment.ImportLegacy(_f.Yael, _f.Dana, _f.Manicure, At(9), At(10, 30), _f.Clock);
        past.Status.ShouldBe(AppointmentStatus.Completed);
        past.DurationMinutes.ShouldBe(90); // recorded times win over the service's 45 minutes
        past.Price.ShouldBe(90m);

        _f.Clock.Now = At(8);
        Appointment.ImportLegacy(_f.Yael, _f.Dana, _f.Manicure, At(9), At(10), _f.Clock).Status.ShouldBe(AppointmentStatus.Booked);

        Should.Throw<DomainException>(() => Appointment.ImportLegacy(_f.Yael, _f.Dana, _f.Manicure, At(10), At(10), _f.Clock))
            .Code.ShouldBe("appointment.legacy_times");
    }

    [Fact]
    public void Online_request_holds_the_slot_until_the_salon_decides()
    {
        var requested = Appointment.BookOnline(_f.Yael, _f.Dana, _f.Manicure, At(10), requiresApproval: true, _f.Clock);
        requested.Status.ShouldBe(AppointmentStatus.Requested);
        requested.BookedOnline.ShouldBeTrue();
        requested.Status.IsBlocking().ShouldBeTrue();
        Should.Throw<DomainException>(() => requested.CheckIn(_f.Clock)).Code.ShouldBe("appointment.invalid_status");

        requested.Confirm(_f.Clock);
        requested.Status.ShouldBe(AppointmentStatus.Booked);

        var declined = Appointment.BookOnline(_f.Yael, _f.Dana, _f.Manicure, At(12), requiresApproval: true, _f.Clock);
        declined.Decline(null, _f.Clock);
        declined.Status.ShouldBe(AppointmentStatus.Cancelled);
        declined.CancelReason.ShouldBe("Declined by the salon");
        Should.Throw<DomainException>(() => declined.Confirm(_f.Clock)).Code.ShouldBe("appointment.invalid_status");

        Appointment.BookOnline(_f.Yael, _f.Dana, _f.Manicure, At(14), requiresApproval: false, _f.Clock).Status.ShouldBe(AppointmentStatus.Booked);
    }

    [Fact]
    public void Reminder_is_due_the_day_before_only_once_and_only_for_early_bookings()
    {
        _f.Clock.Now = At(10).AddDays(-3); // booked three days ahead
        var appointment = Book();

        AppointmentReminders.IsDue(appointment, At(10).AddHours(-25)).ShouldBeFalse(); // too early
        AppointmentReminders.IsDue(appointment, At(10).AddHours(-20)).ShouldBeTrue();
        AppointmentReminders.IsDue(appointment, At(10).AddMinutes(1)).ShouldBeFalse(); // already started

        appointment.MarkReminderSent(_f.Clock);
        AppointmentReminders.IsDue(appointment, At(10).AddHours(-20)).ShouldBeFalse(); // never twice

        _f.Clock.Now = At(10).AddHours(-5); // booked the same day: the confirmation is enough
        AppointmentReminders.IsDue(Book(), At(10).AddHours(-4)).ShouldBeFalse();

        _f.Clock.Now = At(10).AddDays(-3);
        var cancelled = Book();
        cancelled.Cancel(null, _f.Clock);
        AppointmentReminders.IsDue(cancelled, At(10).AddHours(-20)).ShouldBeFalse();
    }
}
