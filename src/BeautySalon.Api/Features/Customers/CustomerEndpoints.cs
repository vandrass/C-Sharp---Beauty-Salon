using BeautySalon.Api.Auth;
using BeautySalon.Api.Common;
using BeautySalon.Domain.Customers;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Features.Customers;

public static class CustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/customers").WithTags("Customers").RequireAuthorization();

        group.MapGet("/", ListAsync).WithName("ListCustomers");
        group.MapGet("/{id:guid}", GetAsync).WithName("GetCustomer");
        group.MapPost("/", CreateAsync).RequireAuthorization(Policies.CustomersManage).WithName("CreateCustomer");
        group.MapPut("/{id:guid}", UpdateAsync).RequireAuthorization(Policies.CustomersManage).WithName("UpdateCustomer");
        group.MapPost("/{id:guid}/archive", ArchiveAsync).RequireAuthorization(Policies.CustomersManage).WithName("ArchiveCustomer");
        group.MapPost("/{id:guid}/restore", RestoreAsync).RequireAuthorization(Policies.CustomersManage).WithName("RestoreCustomer");

        return app;
    }

    /// <summary>Search by name, phone (any formatting) or email. Paged, ordered by last name.</summary>
    internal static async Task<Ok<PagedResponse<CustomerResponse>>> ListAsync(
        AppDbContext db, string? search, bool includeArchived = false, int? page = null, int? pageSize = null,
        CancellationToken ct = default)
    {
        var (p, size) = Paging.Normalize(page, pageSize);
        var query = db.Customers.AsNoTracking();

        if (!includeArchived)
        {
            query = query.Where(c => c.ArchivedAt == null);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var pattern = PersistenceExtensions.LikeContains(term);
            var digits = new string([.. term.Where(char.IsAsciiDigit)]);
            var phonePattern = digits.Length >= 3 ? $"%{digits}%" : null;

            query = query.Where(c =>
                EF.Functions.ILike(c.FirstName + " " + c.LastName, pattern, "\\")
                || EF.Functions.ILike(c.LastName + " " + c.FirstName, pattern, "\\")
                || (c.Email != null && EF.Functions.ILike(c.Email, pattern, "\\"))
                || (phonePattern != null && c.Phone != null && EF.Functions.Like(c.Phone, phonePattern)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ThenBy(c => c.Id)
            .Skip((p - 1) * size).Take(size)
            .ToListAsync(ct);

        return TypedResults.Ok(new PagedResponse<CustomerResponse>(items.ConvertAll(CustomerResponse.From), p, size, total));
    }

    internal static async Task<Results<Ok<CustomerResponse>, NotFound>> GetAsync(Guid id, AppDbContext db, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        return customer is null ? TypedResults.NotFound() : TypedResults.Ok(CustomerResponse.From(customer));
    }

    internal static async Task<Created<CustomerResponse>> CreateAsync(
        SaveCustomerRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var customer = Customer.Create(request.ToDetails(), clock);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created($"/api/v1/customers/{customer.Id}", CustomerResponse.From(customer));
    }

    internal static async Task<Results<Ok<CustomerResponse>, NotFound, ProblemHttpResult>> UpdateAsync(
        Guid id, SaveCustomerRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (request.Version is not { } version)
        {
            return TypedResults.Problem("Version is required when updating.", statusCode: StatusCodes.Status400BadRequest);
        }

        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (customer is null)
        {
            return TypedResults.NotFound();
        }

        db.ExpectVersion(customer, version);
        customer.Update(request.ToDetails(), clock);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(CustomerResponse.From(customer));
    }

    internal static Task<Results<Ok<CustomerResponse>, NotFound>> ArchiveAsync(Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        ChangeAsync(id, db, c => c.Archive(clock), ct);

    internal static Task<Results<Ok<CustomerResponse>, NotFound>> RestoreAsync(Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        ChangeAsync(id, db, c => c.Restore(clock), ct);

    private static async Task<Results<Ok<CustomerResponse>, NotFound>> ChangeAsync(
        Guid id, AppDbContext db, Action<Customer> change, CancellationToken ct)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (customer is null)
        {
            return TypedResults.NotFound();
        }

        change(customer);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(CustomerResponse.From(customer));
    }
}
