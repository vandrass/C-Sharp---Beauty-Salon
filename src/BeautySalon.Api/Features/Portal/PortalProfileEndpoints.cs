using System.ComponentModel.DataAnnotations;
using BeautySalon.Api.Auth;
using BeautySalon.Api.Common;
using BeautySalon.Api.Features.Customers;
using BeautySalon.Api.Features.Scheduling;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Infrastructure.Identity;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Features.Portal;

/// <summary>Email is the sign-in name and is shown read-only; staff notes are never shown or changed here.</summary>
public sealed record MyProfileResponse(
    string FirstName, string LastName, string Email, string? Phone, DateOnly? BirthDate, bool MarketingConsent, uint Version);

public sealed record UpdateMyProfileRequest(
    [property: Required, StringLength(Customer.NameMaxLength)] string FirstName,
    [property: Required, StringLength(Customer.NameMaxLength)] string LastName,
    [property: StringLength(30)] string? Phone,
    DateOnly? BirthDate,
    bool MarketingConsent,
    uint Version);

public sealed record DeleteMyAccountRequest([property: Required] string Password);

/// <summary>
/// The customer's own data (backlog E8-8): edit the profile and marketing consent, download everything, or delete
/// the account. Deleting reuses the owner's anonymization (ADR 0009), so the same data is erased either way.
/// </summary>
public static class PortalProfileEndpoints
{
    public const string DeletedReason = "The customer deleted their account";

    public static IEndpointRouteBuilder MapPortalProfileEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/portal/profile").WithTags("Client portal").RequireAuthorization(Policies.Portal);
        group.MapGet("/", GetAsync).WithName("GetMyProfile");
        group.MapPut("/", UpdateAsync).WithName("UpdateMyProfile");
        group.MapGet("/export", ExportAsync).WithName("ExportMyData");
        group.MapPost("/delete", DeleteAsync).RequireRateLimiting(AuthEndpoints.LoginRateLimitPolicy).WithName("DeleteMyAccount");
        return app;
    }

    internal static async Task<Results<Ok<MyProfileResponse>, ForbidHttpResult>> GetAsync(HttpContext http, AppDbContext db, CancellationToken ct) =>
        await CurrentCustomer.IdAsync(http, db, ct) is { } id && await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) is { } customer
            ? TypedResults.Ok(ToResponse(customer))
            : TypedResults.Forbid();

    internal static async Task<Results<Ok<MyProfileResponse>, ForbidHttpResult>> UpdateAsync(
        UpdateMyProfileRequest request, HttpContext http, AppDbContext db, UserManager<AppUser> users, TimeProvider clock, CancellationToken ct)
    {
        if (await CurrentCustomer.IdAsync(http, db, ct) is not { } id || await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct) is not { } customer)
        {
            return TypedResults.Forbid();
        }

        db.ExpectVersion(customer, request.Version);
        customer.Update(new CustomerDetails(
            request.FirstName, request.LastName, request.Phone, customer.Email, request.BirthDate, customer.Notes, request.MarketingConsent), clock);
        await db.SaveChangesAsync(ct);

        if (await users.GetUserAsync(http.User) is { } user && user.DisplayName != customer.FullName)
        {
            user.DisplayName = customer.FullName;
            await users.UpdateAsync(user);
        }

        return TypedResults.Ok(ToResponse(customer));
    }

    /// <summary>Right of access: the same JSON file the owner can download for this customer.</summary>
    internal static async Task<Results<FileContentHttpResult, NotFound, ForbidHttpResult>> ExportAsync(
        HttpContext http, AppDbContext db, SalonTimeZone zone, TimeProvider clock, CancellationToken ct)
    {
        if (await CurrentCustomer.IdAsync(http, db, ct) is not { } id)
        {
            return TypedResults.Forbid();
        }

        return (await CustomerEndpoints.ExportAsync(id, db, zone, clock, ct)).Result switch
        {
            FileContentHttpResult file => file,
            _ => TypedResults.NotFound(),
        };
    }

    /// <summary>
    /// Right to erasure, by the customer: confirmed with the password. Upcoming appointments are cancelled (the salon
    /// sees why), personal data is anonymized as the owner would, and the login is removed.
    /// </summary>
    internal static async Task<Results<NoContent, ForbidHttpResult, ValidationProblem>> DeleteAsync(
        DeleteMyAccountRequest request, HttpContext http, AppDbContext db, UserManager<AppUser> users, SignInManager<AppUser> signIn,
        TimeProvider clock, ICalendarNotifier notifier, CancellationToken ct)
    {
        var user = await users.GetUserAsync(http.User);
        if (user?.CustomerId is not { } id)
        {
            return TypedResults.Forbid();
        }

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["password"] = ["The password is not correct."] });
        }

        var now = clock.GetUtcNow();
        var upcoming = await db.Appointments
            .Where(a => a.CustomerId == id && a.StartsAt > now
                && (a.Status == AppointmentStatus.Booked || a.Status == AppointmentStatus.Requested || a.Status == AppointmentStatus.CheckedIn))
            .ToListAsync(ct);
        foreach (var appointment in upcoming)
        {
            appointment.Cancel(DeletedReason, clock);
        }

        await db.SaveChangesAsync(ct);
        await notifier.ChangedAsync([.. upcoming.Select(a => a.StartsAt)]);

        await CustomerEndpoints.AnonymizeAsync(id, db, clock, ct);
        await signIn.SignOutAsync();
        await users.DeleteAsync(user);
        return TypedResults.NoContent();
    }

    private static MyProfileResponse ToResponse(Customer c) =>
        new(c.FirstName, c.LastName, c.Email ?? string.Empty, c.Phone, c.BirthDate, c.MarketingConsent, c.Version);
}
