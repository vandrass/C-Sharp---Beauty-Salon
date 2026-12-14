using BeautySalon.Domain.Scheduling;
using BeautySalon.Infrastructure.Email;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BeautySalon.Api.Features.Portal;

public sealed class ReminderOptions
{
    public const string SectionName = "Reminders";

    public bool Enabled { get; set; } = true;

    /// <summary>How often due reminders are looked for.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(15);
}

/// <summary>
/// Queues "see you tomorrow" emails (backlog E8-7) for every customer with an email address, however they booked.
/// Rules in <see cref="AppointmentReminders"/>. The email goes through the outbox in the same save that marks the
/// appointment, and two instances can't both send: the second save fails its version check and is skipped.
/// </summary>
public sealed partial class AppointmentReminderService(
    IServiceScopeFactory scopes, IOptions<ReminderOptions> options, TimeProvider clock, ILogger<AppointmentReminderService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(options.Value.Interval, clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var sent = await SendDueAsync(scope.ServiceProvider, clock.GetUtcNow(), stoppingToken);
                if (sent > 0)
                {
                    LogQueued(logger, sent);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                LogFailed(logger, e); // try again next round
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Queues every reminder due at <paramref name="now"/>; returns how many. Public for tests.</summary>
    public static async Task<int> SendDueAsync(IServiceProvider services, DateTimeOffset now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(services);
        var db = services.GetRequiredService<AppDbContext>();
        var zone = services.GetRequiredService<SalonTimeZone>();
        var outbox = services.GetRequiredService<IEmailOutbox>();
        var urls = services.GetRequiredService<IOptions<AppUrlOptions>>().Value;
        var stamp = new StoppedClock(now);

        var until = now + AppointmentReminders.Window;
        var candidates = await (
            from a in db.Appointments
            where a.Status == AppointmentStatus.Booked && a.ReminderSentAt == null && a.StartsAt > now && a.StartsAt <= until
            join c in db.Customers on a.CustomerId equals c.Id
            where c.Email != null && c.AnonymizedAt == null
            join s in db.StaffMembers on a.StaffMemberId equals s.Id
            select new { Appointment = a, c.Email, Name = c.FirstName + " " + c.LastName, StaffName = s.FirstName, c.PreferredLanguage })
            .ToListAsync(ct);

        var due = candidates.Where(x => AppointmentReminders.IsDue(x.Appointment, now)).ToList();
        if (due.Count == 0)
        {
            return 0;
        }

        var salon = await db.SalonProfiles.AsNoTracking().FirstAsync(ct);
        var link = PortalBookingEndpoints.MyAppointmentsLink(urls);
        foreach (var x in due)
        {
            x.Appointment.MarkReminderSent(stamp);
            outbox.Enqueue(EmailTemplates.AppointmentReminder(
                x.Email!, x.Name, PortalBookingEndpoints.Summary(x.Appointment, x.StaffName, salon.Currency, zone), link, salon, x.PreferredLanguage));
        }

        await db.SaveChangesAsync(ct);
        return due.Count;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Queued {Count} appointment reminder(s)")]
    private static partial void LogQueued(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Appointment reminders failed; retrying next round")]
    private static partial void LogFailed(ILogger logger, Exception exception);

    private sealed class StoppedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
