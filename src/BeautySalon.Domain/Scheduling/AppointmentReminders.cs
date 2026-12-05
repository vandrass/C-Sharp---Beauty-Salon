namespace BeautySalon.Domain.Scheduling;

/// <summary>When a customer gets the "see you tomorrow" email (backlog E8-7, ADR 0011).</summary>
public static class AppointmentReminders
{
    /// <summary>Reminders go out during the last day before the appointment.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(24);

    /// <summary>
    /// Due when the appointment is confirmed (Booked), starts within the next 24 hours, hasn't had a reminder, and was
    /// booked at least a day ahead: a later booking just got its confirmation, so a reminder would be noise.
    /// </summary>
    public static bool IsDue(Appointment appointment, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(appointment);
        return appointment.Status == AppointmentStatus.Booked
            && appointment.ReminderSentAt is null
            && appointment.StartsAt > now
            && appointment.StartsAt <= now + Window
            && appointment.CreatedAt <= appointment.StartsAt - Window;
    }
}
