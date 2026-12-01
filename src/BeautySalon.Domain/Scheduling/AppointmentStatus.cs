namespace BeautySalon.Domain.Scheduling;

public enum AppointmentStatus
{
    Booked,
    CheckedIn,
    Completed,
    Cancelled,
    NoShow,

    /// <summary>Booked online while the salon approves bookings by hand (ADR 0011). Holds the slot until confirmed or declined.</summary>
    Requested,
}

public static class AppointmentStatuses
{
    /// <summary>Statuses that occupy the staff member's (and customer's) time. Must match the DB exclusion constraints.</summary>
    public static readonly IReadOnlyList<AppointmentStatus> Blocking =
        [AppointmentStatus.Booked, AppointmentStatus.CheckedIn, AppointmentStatus.Completed, AppointmentStatus.Requested];

    public static bool IsBlocking(this AppointmentStatus status) => Blocking.Contains(status);
}
