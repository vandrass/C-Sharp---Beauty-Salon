using BeautySalon.Api.Auth;
using BeautySalon.Api.Common;
using BeautySalon.Domain.Staff;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Features.Staff;

public static class StaffEndpoints
{
    public static IEndpointRouteBuilder MapStaffEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/staff").WithTags("Staff").RequireAuthorization(Policies.BackOffice);

        group.MapGet("/", ListAsync).WithName("ListStaff");
        group.MapGet("/{id:guid}", GetAsync).WithName("GetStaffMember");
        group.MapPost("/", CreateAsync).RequireAuthorization(Policies.StaffManage).WithName("CreateStaffMember");
        group.MapPut("/{id:guid}", UpdateAsync).RequireAuthorization(Policies.StaffManage).WithName("UpdateStaffMember");
        group.MapPut("/{id:guid}/working-hours", SetWorkingHoursAsync).RequireAuthorization(Policies.StaffManage).WithName("SetStaffWorkingHours");
        group.MapPut("/{id:guid}/services", SetServicesAsync).RequireAuthorization(Policies.StaffManage).WithName("SetStaffServices");
        group.MapPost("/{id:guid}/archive", ArchiveAsync).RequireAuthorization(Policies.StaffManage).WithName("ArchiveStaffMember");
        group.MapPost("/{id:guid}/restore", RestoreAsync).RequireAuthorization(Policies.StaffManage).WithName("RestoreStaffMember");

        return app;
    }

    internal static async Task<Ok<List<StaffSummaryResponse>>> ListAsync(AppDbContext db, bool includeArchived = false, CancellationToken ct = default)
    {
        var query = db.StaffMembers.AsNoTracking();
        if (!includeArchived)
        {
            query = query.Where(s => s.ArchivedAt == null);
        }

        var staff = await query.OrderBy(s => s.FirstName).ThenBy(s => s.LastName).ToListAsync(ct);
        return TypedResults.Ok(staff.ConvertAll(StaffSummaryResponse.From));
    }

    internal static async Task<Results<Ok<StaffResponse>, NotFound>> GetAsync(Guid id, AppDbContext db, CancellationToken ct)
    {
        var member = await db.StaffMembers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        return member is null ? TypedResults.NotFound() : TypedResults.Ok(StaffResponse.From(member));
    }

    internal static async Task<Created<StaffResponse>> CreateAsync(SaveStaffRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var member = StaffMember.Create(request.ToDetails(), clock);
        db.StaffMembers.Add(member);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created($"/api/v1/staff/{member.Id}", StaffResponse.From(member));
    }

    internal static async Task<Results<Ok<StaffResponse>, NotFound, ProblemHttpResult>> UpdateAsync(
        Guid id, SaveStaffRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (request.Version is not { } version)
        {
            return TypedResults.Problem("Version is required when updating.", statusCode: StatusCodes.Status400BadRequest);
        }

        return await ChangeAsync(id, version, db, m => m.Update(request.ToDetails(), clock), ct);
    }

    internal static Task<Results<Ok<StaffResponse>, NotFound, ProblemHttpResult>> SetWorkingHoursAsync(
        Guid id, SetWorkingHoursRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        ChangeAsync(
            id,
            request.Version,
            db,
            m => m.SetWorkingHours(request.Periods.Select(p => new WorkingPeriod(p.Day, p.Start, p.End)), clock),
            ct);

    internal static async Task<Results<Ok<StaffResponse>, NotFound, ProblemHttpResult>> SetServicesAsync(
        Guid id, SetStaffServicesRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var wanted = request.ServiceIds.Distinct().ToList();
        var known = await db.Services
            .Where(s => wanted.Contains(s.Id) && s.ArchivedAt == null)
            .Select(s => s.Id)
            .ToListAsync(ct);

        if (known.Count != wanted.Count)
        {
            return TypedResults.Problem(
                "One or more services do not exist or are archived.",
                statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?> { ["code"] = "staff.unknown_service" });
        }

        return await ChangeAsync(id, request.Version, db, m => m.SetServices(wanted, clock), ct);
    }

    internal static Task<Results<Ok<StaffResponse>, NotFound, ProblemHttpResult>> ArchiveAsync(
        Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        ChangeAsync(id, expectedVersion: null, db, m => m.Archive(clock), ct);

    internal static Task<Results<Ok<StaffResponse>, NotFound, ProblemHttpResult>> RestoreAsync(
        Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        ChangeAsync(id, expectedVersion: null, db, m => m.Restore(clock), ct);

    private static async Task<Results<Ok<StaffResponse>, NotFound, ProblemHttpResult>> ChangeAsync(
        Guid id, uint? expectedVersion, AppDbContext db, Action<StaffMember> change, CancellationToken ct)
    {
        var member = await db.StaffMembers.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (member is null)
        {
            return TypedResults.NotFound();
        }

        if (expectedVersion is { } version)
        {
            db.ExpectVersion(member, version);
        }

        change(member);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(StaffResponse.From(member));
    }
}
