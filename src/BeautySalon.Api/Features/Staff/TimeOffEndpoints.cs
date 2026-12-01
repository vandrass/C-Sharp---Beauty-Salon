using System.ComponentModel.DataAnnotations;
using BeautySalon.Api.Auth;
using BeautySalon.Api.Features.Scheduling;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Staff;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Features.Staff;

/// <summary>
/// Whole days: leave times empty (end date is inclusive). Part of a day: give start and end times.
/// </summary>
public sealed record CreateTimeOffRequest(
    DateOnly StartDate,
    DateOnly EndDate,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    [property: StringLength(TimeOff.ReasonMaxLength)] string? Reason);

public sealed record TimeOffResponse(
    Guid Id,
    DateOnly StartDate,
    DateOnly EndDate,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    bool AllDay,
    string? Reason,
    /// <summary>Booked appointments inside this period that need to be moved or cancelled.</summary>
    int ConflictingAppointments);

public static class TimeOffEndpoints
{
    public static IEndpointRouteBuilder MapTimeOffEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/staff/{staffId:guid}/time-off").WithTags("Staff").RequireAuthorization(Policies.BackOffice);
        group.MapGet("/", ListAsync).WithName("ListTimeOff");
        group.MapPost("/", CreateAsync).RequireAuthorization(Policies.StaffManage).WithName("CreateTimeOff");
        group.MapDelete("/{id:guid}", DeleteAsync).RequireAuthorization(Policies.StaffManage).WithName("DeleteTimeOff");
        return app;
    }

    /// <summary>Upcoming and current time off (anything that ends after the start of <paramref name="from"/>, default today).</summary>
    internal static async Task<Ok<List<TimeOffResponse>>> ListAsync(
        Guid staffId, AppDbContext db, SalonTimeZone zone, TimeProvider clock, DateOnly? from = null, CancellationToken ct = default)
    {
        var since = zone.DayBounds(from ?? zone.LocalDate(clock.GetUtcNow())).Start;
        var items = await db.TimeOff.AsNoTracking()
            .Where(t => t.StaffMemberId == staffId && t.EndsAt > since)
            .OrderBy(t => t.StartsAt)
            .ToListAsync(ct);

        var conflicts = await CountConflictsAsync(db, staffId, items, ct);
        return TypedResults.Ok(items.ConvertAll(t => ToResponse(t, zone, conflicts.GetValueOrDefault(t.Id))));
    }

    internal static async Task<Results<Created<TimeOffResponse>, NotFound, ProblemHttpResult>> CreateAsync(
        Guid staffId, CreateTimeOffRequest request, AppDbContext db, SalonTimeZone zone, TimeProvider clock,
        ICalendarNotifier notifier, CancellationToken ct)
    {
        var member = await db.StaffMembers.FirstOrDefaultAsync(s => s.Id == staffId, ct);
        if (member is null)
        {
            return TypedResults.NotFound();
        }

        if ((request.StartTime is null) != (request.EndTime is null))
        {
            return TypedResults.Problem("Give both start and end time, or neither for whole days.", statusCode: StatusCodes.Status400BadRequest);
        }

        var (startsAt, endsAt) = request.StartTime is { } st && request.EndTime is { } et
            ? (zone.ToInstant(request.StartDate, st), zone.ToInstant(request.EndDate, et))
            : (zone.DayBounds(request.StartDate).Start, zone.DayBounds(request.EndDate).End);

        var timeOff = TimeOff.Create(member, startsAt, endsAt, request.Reason, clock);
        db.TimeOff.Add(timeOff);
        await db.SaveChangesAsync(ct);
        await notifier.ChangedAsync(startsAt, endsAt);

        var conflicts = await CountConflictsAsync(db, staffId, [timeOff], ct);
        return TypedResults.Created(
            $"/api/v1/staff/{staffId}/time-off/{timeOff.Id}",
            ToResponse(timeOff, zone, conflicts.GetValueOrDefault(timeOff.Id)));
    }

    internal static async Task<Results<NoContent, NotFound>> DeleteAsync(
        Guid staffId, Guid id, AppDbContext db, ICalendarNotifier notifier, CancellationToken ct)
    {
        var timeOff = await db.TimeOff.FirstOrDefaultAsync(t => t.Id == id && t.StaffMemberId == staffId, ct);
        if (timeOff is null)
        {
            return TypedResults.NotFound();
        }

        db.TimeOff.Remove(timeOff);
        await db.SaveChangesAsync(ct);
        await notifier.ChangedAsync(timeOff.StartsAt, timeOff.EndsAt);
        return TypedResults.NoContent();
    }

    private static async Task<Dictionary<Guid, int>> CountConflictsAsync(AppDbContext db, Guid staffId, List<TimeOff> items, CancellationToken ct)
    {
        if (items.Count == 0)
        {
            return [];
        }

        var from = items.Min(t => t.StartsAt);
        var to = items.Max(t => t.EndsAt);
        var booked = await db.Appointments.AsNoTracking()
            .Where(a => a.StaffMemberId == staffId && a.Status == AppointmentStatus.Booked && a.StartsAt < to && a.EndsAt > from)
            .Select(a => new { a.StartsAt, a.EndsAt })
            .ToListAsync(ct);

        return items.ToDictionary(t => t.Id, t => booked.Count(a => t.Overlaps(a.StartsAt, a.EndsAt)));
    }

    private static TimeOffResponse ToResponse(TimeOff t, SalonTimeZone zone, int conflicts)
    {
        var start = zone.ToLocal(t.StartsAt);
        var end = zone.ToLocal(t.EndsAt);
        var allDay = start.TimeOfDay == TimeSpan.Zero && end.TimeOfDay == TimeSpan.Zero;
        return new TimeOffResponse(
            t.Id,
            DateOnly.FromDateTime(start.DateTime),
            DateOnly.FromDateTime(allDay ? end.DateTime.AddDays(-1) : end.DateTime),
            allDay ? null : TimeOnly.FromDateTime(start.DateTime),
            allDay ? null : TimeOnly.FromDateTime(end.DateTime),
            allDay,
            t.Reason,
            conflicts);
    }
}
