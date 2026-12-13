using System.ComponentModel.DataAnnotations;
using BeautySalon.Domain.Common;
using BeautySalon.Infrastructure.Identity;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Auth;

public sealed record LoginRequest(
    [property: Required, EmailAddress] string Email,
    [property: Required] string Password,
    bool RememberMe = false);

public sealed record ChangePasswordRequest(
    [property: Required] string CurrentPassword,
    [property: Required, StringLength(128, MinimumLength = 10)] string NewPassword);

/// <summary>The language picked in the app (ADR 0013): "en", "he" or "ru".</summary>
public sealed record ChangeLanguageRequest([property: Required, StringLength(Languages.MaxLength)] string Language);

public sealed record CurrentUserResponse(
    Guid Id, string Email, string DisplayName, IReadOnlyList<string> Roles, Guid? StaffMemberId = null, Guid? CustomerId = null,
    string? Language = null);

public static class AuthEndpoints
{
    public const string LoginRateLimitPolicy = "login";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/login", LoginAsync).RequireRateLimiting(LoginRateLimitPolicy).AllowAnonymous();
        group.MapPost("/logout", LogoutAsync).RequireAuthorization();
        group.MapGet("/me", MeAsync).RequireAuthorization();
        group.MapPost("/change-password", ChangePasswordAsync).RequireAuthorization().RequireRateLimiting(LoginRateLimitPolicy);
        group.MapPut("/language", ChangeLanguageAsync).RequireAuthorization();

        return app;
    }

    internal static async Task<Results<Ok<CurrentUserResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request, SignInManager<AppUser> signIn, UserManager<AppUser> users)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is not null)
        {
            // A client-portal account must confirm its email first (only said after the right password).
            if (!user.EmailConfirmed && await users.CheckPasswordAsync(user, request.Password))
            {
                return TypedResults.Problem(
                    "Confirm your email address first: check your inbox for our link, or ask for a new one.",
                    statusCode: StatusCodes.Status403Forbidden,
                    extensions: new Dictionary<string, object?> { ["code"] = "account.email_not_confirmed" });
            }

            var result = await signIn.PasswordSignInAsync(user, request.Password, request.RememberMe, lockoutOnFailure: true);
            if (result.Succeeded)
            {
                return TypedResults.Ok(await ToResponseAsync(user, users));
            }

            if (result.IsLockedOut)
            {
                return TypedResults.Problem(
                    "Too many failed attempts. Try again in a few minutes.", statusCode: StatusCodes.Status423Locked);
            }
        }

        // Same message for unknown email and wrong password: don't reveal which accounts exist.
        return TypedResults.Problem("Invalid email or password.", statusCode: StatusCodes.Status401Unauthorized);
    }

    internal static async Task<NoContent> LogoutAsync(SignInManager<AppUser> signIn)
    {
        await signIn.SignOutAsync();
        return TypedResults.NoContent();
    }

    internal static async Task<Results<Ok<CurrentUserResponse>, UnauthorizedHttpResult>> MeAsync(
        HttpContext http, UserManager<AppUser> users)
    {
        var user = await users.GetUserAsync(http.User);
        return user is null ? TypedResults.Unauthorized() : TypedResults.Ok(await ToResponseAsync(user, users));
    }

    internal static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem>> ChangePasswordAsync(
        ChangePasswordRequest request, HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            var errors = result.Errors
                .GroupBy(e => e.Code == "PasswordMismatch" ? nameof(request.CurrentPassword) : nameof(request.NewPassword))
                .ToDictionary(g => g.Key, g => g.Select(e => e.Code == "PasswordMismatch" ? "Current password is incorrect." : e.Description).ToArray());
            return TypedResults.ValidationProblem(errors);
        }

        // New security stamp invalidates other sessions; refresh this one.
        await signIn.RefreshSignInAsync(user);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Remembers the language the user picked, so emails reach them in it (password reset; for client-portal
    /// accounts also booking emails and reminders, through the linked customer record).
    /// </summary>
    internal static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem>> ChangeLanguageAsync(
        ChangeLanguageRequest request, HttpContext http, UserManager<AppUser> users, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        string language;
        try
        {
            language = Languages.Required(request.Language);
        }
        catch (DomainException e)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["language"] = [e.Message] });
        }

        if (user.CustomerId is { } customerId)
        {
            var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == customerId && c.AnonymizedAt == null, ct);
            customer?.SetPreferredLanguage(language, clock);
            await db.SaveChangesAsync(ct);
        }

        if (user.Language != language)
        {
            user.Language = language;
            await users.UpdateAsync(user);
        }

        return TypedResults.NoContent();
    }

    internal static async Task<CurrentUserResponse> ToResponseAsync(AppUser user, UserManager<AppUser> users)
    {
        var roles = await users.GetRolesAsync(user);
        return new CurrentUserResponse(user.Id, user.Email!, user.DisplayName, [.. roles], user.StaffMemberId, user.CustomerId, user.Language);
    }
}
