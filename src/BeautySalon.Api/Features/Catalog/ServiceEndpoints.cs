using BeautySalon.Api.Auth;
using BeautySalon.Api.Common;
using BeautySalon.Domain.Catalog;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Features.Catalog;

/// <summary>Catalog → Services. One vertical slice: endpoint + handler + persistence in one place.</summary>
public static class ServiceEndpoints
{
    public static IEndpointRouteBuilder MapServiceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/services").WithTags("Services").RequireAuthorization(Policies.BackOffice);

        group.MapGet("/", ListAsync).WithName("ListServices");
        group.MapGet("/{id:guid}", GetAsync).WithName("GetService");
        group.MapPost("/", CreateAsync).RequireAuthorization(Policies.CatalogManage).WithName("CreateService");
        group.MapPut("/{id:guid}", UpdateAsync).RequireAuthorization(Policies.CatalogManage).WithName("UpdateService");
        group.MapPost("/{id:guid}/archive", ArchiveAsync).RequireAuthorization(Policies.CatalogManage).WithName("ArchiveService");
        group.MapPost("/{id:guid}/restore", RestoreAsync).RequireAuthorization(Policies.CatalogManage).WithName("RestoreService");

        return app;
    }

    internal static async Task<Ok<List<ServiceResponse>>> ListAsync(
        AppDbContext db, string? search, bool includeArchived = false, CancellationToken ct = default)
    {
        var query = db.Services.AsNoTracking();

        if (!includeArchived)
        {
            query = query.Where(s => s.ArchivedAt == null);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{EscapeLike(search.Trim())}%";
            query = query.Where(s => EF.Functions.ILike(s.Name, pattern, "\\"));
        }

        var services = await query.OrderBy(s => s.Name).Take(500).ToListAsync(ct);
        return TypedResults.Ok(services.ConvertAll(ServiceResponse.From));
    }

    internal static async Task<Results<Ok<ServiceResponse>, NotFound>> GetAsync(Guid id, AppDbContext db, CancellationToken ct)
    {
        var service = await db.Services.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        return service is null ? TypedResults.NotFound() : TypedResults.Ok(ServiceResponse.From(service));
    }

    internal static async Task<Results<Created<ServiceResponse>, ProblemHttpResult>> CreateAsync(
        CreateServiceRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (await NameTakenAsync(db, request.Name, exceptId: null, ct))
        {
            return Problems.Conflict("service.name_taken", "A service with this name already exists.");
        }

        var service = Service.Create(request.Name, request.Description, request.DurationMinutes, request.Price, clock);
        db.Services.Add(service);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/v1/services/{service.Id}", ServiceResponse.From(service));
    }

    internal static async Task<Results<Ok<ServiceResponse>, NotFound, ProblemHttpResult>> UpdateAsync(
        Guid id, UpdateServiceRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var service = await db.Services.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (service is null)
        {
            return TypedResults.NotFound();
        }

        if (await NameTakenAsync(db, request.Name, exceptId: id, ct))
        {
            return Problems.Conflict("service.name_taken", "A service with this name already exists.");
        }

        // Optimistic concurrency: the client must send the version it last saw.
        db.Entry(service).Property(s => s.Version).OriginalValue = request.Version;
        service.Update(request.Name, request.Description, request.DurationMinutes, request.Price, clock);
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(ServiceResponse.From(service));
    }

    internal static async Task<Results<Ok<ServiceResponse>, NotFound>> ArchiveAsync(
        Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var service = await db.Services.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (service is null)
        {
            return TypedResults.NotFound();
        }

        service.Archive(clock);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(ServiceResponse.From(service));
    }

    internal static async Task<Results<Ok<ServiceResponse>, NotFound, ProblemHttpResult>> RestoreAsync(
        Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var service = await db.Services.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (service is null)
        {
            return TypedResults.NotFound();
        }

        if (service.IsArchived && await NameTakenAsync(db, service.Name, exceptId: id, ct))
        {
            return Problems.Conflict("service.name_taken", "An active service with this name already exists.");
        }

        service.Restore(clock);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(ServiceResponse.From(service));
    }

    private static Task<bool> NameTakenAsync(AppDbContext db, string name, Guid? exceptId, CancellationToken ct)
    {
        // Case-insensitive exact match (ILIKE without wildcards); the unique index is the final guard.
        var pattern = EscapeLike(name.Trim());
        return db.Services.AnyAsync(
            s => s.ArchivedAt == null && s.Id != exceptId && EF.Functions.ILike(s.Name, pattern, "\\"), ct);
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("%", "\\%", StringComparison.Ordinal)
             .Replace("_", "\\_", StringComparison.Ordinal);
}
