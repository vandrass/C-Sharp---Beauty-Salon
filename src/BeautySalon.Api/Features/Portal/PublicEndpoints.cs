using BeautySalon.Api.Auth;
using BeautySalon.Api.Features.Scheduling;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Features.Portal;

/// <summary>What anyone may see without signing in (backlog E8-1): salon details, services, prices and free times.</summary>
public static class PublicEndpoints
{
    public const string RateLimitPolicy = "public";

    public static IEndpointRouteBuilder MapPublicEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/public").WithTags("Public").AllowAnonymous().RequireRateLimiting(RateLimitPolicy);
        group.MapGet("/salon", SalonAsync).WithName("GetPublicSalon");
        group.MapGet("/services", ServicesAsync).WithName("ListPublicServices");
        group.MapGet("/availability", AvailabilityAsync).WithName("GetPublicAvailability");
        return app;
    }

    internal static async Task<Ok<PublicSalonResponse>> SalonAsync(AppDbContext db, SalonTimeZone zone, CancellationToken ct)
    {
        var salon = await db.SalonProfiles.AsNoTracking().FirstAsync(ct);
        var policy = await db.OnlineBookingPolicies.AsNoTracking().FirstAsync(ct);
        var periods = (await db.StaffMembers.AsNoTracking().Where(s => s.ArchivedAt == null).ToListAsync(ct))
            .SelectMany(s => s.WorkingHours)
            .ToList();

        // The salon is open when at least one person works: earliest start to latest end per weekday.
        var hours = periods
            .GroupBy(p => p.Day)
            .OrderBy(g => g.Key) // Sunday first, like the salon's week
            .Select(g => new OpeningHours(g.Key, g.Min(p => p.Start), g.Max(p => p.End)))
            .ToList();

        return TypedResults.Ok(new PublicSalonResponse(
            salon.Name, salon.Address, salon.Phone, salon.Email, salon.Currency, zone.Zone.Id, hours,
            OnlineBookingRulesResponse.From(policy)));
    }

    /// <summary>Active services that at least one active staff member performs, with who performs them.</summary>
    internal static async Task<Ok<List<PublicServiceResponse>>> ServicesAsync(AppDbContext db, CancellationToken ct)
    {
        var services = await db.Services.AsNoTracking().Where(s => s.ArchivedAt == null).OrderBy(s => s.Name).ToListAsync(ct);
        var staff = await db.StaffMembers.AsNoTracking().Where(s => s.ArchivedAt == null).OrderBy(s => s.FirstName).ToListAsync(ct);

        var result = services
            .Select(s => new PublicServiceResponse(
                s.Id, s.Name, s.Description, s.DurationMinutes, s.Price,
                [.. staff.Where(m => m.CanPerform(s.Id)).Select(m => new PublicStaff(m.Id, m.FirstName))]))
            .Where(s => s.Staff.Count > 0)
            .ToList();
        return TypedResults.Ok(result);
    }

    /// <summary>
    /// Free start times a customer may book, after the online rules (minimum notice, how far ahead). A signed-in
    /// customer also doesn't see times that clash with their own appointments.
    /// </summary>
    internal static async Task<Results<Ok<PublicSlotsResponse>, NotFound>> AvailabilityAsync(
        Guid serviceId, DateOnly date, HttpContext http, AppDbContext db, SalonTimeZone zone, TimeProvider clock,
        Guid? staffMemberId = null, CancellationToken ct = default)
    {
        var policy = await db.OnlineBookingPolicies.AsNoTracking().FirstAsync(ct);
        var now = clock.GetUtcNow();
        var today = zone.LocalDate(now);
        if (!policy.Enabled || date < today || date > policy.LastBookableDate(today))
        {
            return TypedResults.Ok(new PublicSlotsResponse(date, []));
        }

        var customerId = http.User.IsInRole(Domain.Identity.Roles.Customer) ? await CurrentCustomer.IdAsync(http, db, ct) : null;
        var availability = await SchedulingEndpoints.GetAvailabilityAsync(serviceId, date, db, zone, clock, staffMemberId, customerId, null, ct);
        if (availability.Result is not Ok<List<StaffSlots>> ok)
        {
            return TypedResults.NotFound();
        }

        var earliest = policy.EarliestStart(now);
        var firstNames = await db.StaffMembers.AsNoTracking()
            .Where(s => ok.Value!.Select(x => x.StaffMemberId).Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.FirstName, ct);

        var staff = ok.Value!
            .Select(s => new PublicStaffSlots(
                s.StaffMemberId,
                firstNames.GetValueOrDefault(s.StaffMemberId, s.StaffName),
                [.. s.Slots.Where(t => zone.ToInstant(date, t) >= earliest)]))
            .ToList();
        return TypedResults.Ok(new PublicSlotsResponse(date, staff));
    }
}
