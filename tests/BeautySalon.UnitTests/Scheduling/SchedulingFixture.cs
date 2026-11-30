using BeautySalon.Domain.Catalog;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Staff;

namespace BeautySalon.UnitTests.Scheduling;

/// <summary>Salon in Israel (UTC+2 in winter). 2026-12-06 is a Sunday.</summary>
internal sealed class SchedulingFixture
{
    public static readonly DateOnly Sunday = new(2026, 12, 6);
    public static readonly SalonTimeZone Zone = SalonTimeZone.FromId("Asia/Jerusalem");

    public FixedClock Clock { get; } = new(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero));

    public Service Manicure { get; }
    public Service Massage { get; }
    public StaffMember Dana { get; }
    public Customer Yael { get; }

    public SchedulingFixture()
    {
        Manicure = Service.Create("Manicure", null, 45, 90m, Clock);
        Massage = Service.Create("Massage", null, 60, 250m, Clock);
        Yael = Customer.Create(new CustomerDetails("Yael", "Cohen", "0501234567", null, null, null, false), Clock);

        Dana = StaffMember.Create(new StaffDetails("Dana", "Levi", null, null, null, "#C2185B"), Clock);
        Dana.SetServices([Manicure.Id], Clock);
        Dana.SetWorkingHours(
        [
            new WorkingPeriod(DayOfWeek.Sunday, new TimeOnly(9, 0), new TimeOnly(13, 0)),
            new WorkingPeriod(DayOfWeek.Sunday, new TimeOnly(14, 0), new TimeOnly(17, 0)),
        ], Clock);
    }

    /// <summary>Local wall-clock time on <see cref="Sunday"/> as an instant.</summary>
    public static DateTimeOffset At(int hour, int minute = 0) => Zone.ToInstant(Sunday, new TimeOnly(hour, minute));

    public static TimeInterval Busy(int fromHour, int fromMinute, int toHour, int toMinute) =>
        new(At(fromHour, fromMinute), At(toHour, toMinute));
}
