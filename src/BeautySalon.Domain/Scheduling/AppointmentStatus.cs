namespace BeautySalon.Domain.Scheduling;

public enum AppointmentStatus
{
    Booked,
    CheckedIn,
    Completed,
    Cancelled,
    NoShow,
}

public static class AppointmentStatuses
{
    /// <summary>Statuses that occupy the staff member's (and customer's) time. Must match the DB exclusion constraints.</summary>
    public static readonly IReadOnlyList<AppointmentStatus> Blocking =
        [AppointmentStatus.Booked, AppointmentStatus.CheckedIn, AppointmentStatus.Completed];

    public static bool IsBlocking(this AppointmentStatus status) => Blocking.Contains(status);
}
