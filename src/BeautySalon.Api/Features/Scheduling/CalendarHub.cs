using BeautySalon.Api.Auth;
using BeautySalon.Domain.Scheduling;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BeautySalon.Api.Features.Scheduling;

/// <summary>Pushes "calendar changed" events so every open calendar refreshes without polling.</summary>
[Authorize(Policy = Policies.BackOffice)]
public sealed class CalendarHub : Hub
{
    public const string Path = "/hubs/calendar";
    public const string ChangedEvent = "calendarChanged";
}

public sealed record CalendarChanged(IReadOnlyList<DateOnly> Dates);

public interface ICalendarNotifier
{
    Task ChangedAsync(params DateTimeOffset[] instants);
}

internal sealed class CalendarNotifier(IHubContext<CalendarHub> hub, SalonTimeZone zone) : ICalendarNotifier
{
    public Task ChangedAsync(params DateTimeOffset[] instants)
    {
        var dates = instants.Select(zone.LocalDate).Distinct().Order().ToList();
        return hub.Clients.All.SendAsync(CalendarHub.ChangedEvent, new CalendarChanged(dates));
    }
}
