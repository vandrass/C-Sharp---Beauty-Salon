using System.ComponentModel.DataAnnotations;
using BeautySalon.Infrastructure.Email;
using BeautySalon.Infrastructure.Identity;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BeautySalon.Api.Auth;

public sealed record ForgotPasswordRequest([property: Required, EmailAddress] string Email);

public sealed record ResetPasswordRequest(
    [property: Required, EmailAddress] string Email,
    [property: Required] string Token,
    [property: Required, StringLength(128, MinimumLength = 10)] string NewPassword);

public sealed record AcceptInvitationRequest(
    [property: Required, EmailAddress] string Email,
    [property: Required] string Token,
    [property: Required, StringLength(128, MinimumLength = 10)] string Password);

/// <summary>Self-service account flows that work without being signed in.</summary>
public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth").AllowAnonymous().RequireRateLimiting(AuthEndpoints.LoginRateLimitPolicy);
        group.MapPost("/forgot-password", ForgotPasswordAsync);
        group.MapPost("/reset-password", ResetPasswordAsync);
        group.MapPost("/accept-invite", AcceptInvitationAsync);
        return app;
    }

    /// <summary>Always 202, whether or not the account exists (no account enumeration).</summary>
    internal static async Task<Accepted> ForgotPasswordAsync(
        ForgotPasswordRequest request, UserManager<AppUser> users, AppDbContext db, IEmailOutbox outbox,
        IOptions<AppUrlOptions> urls, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is { EmailConfirmed: true } && await users.HasPasswordAsync(user))
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            var salon = await db.SalonProfiles.AsNoTracking().FirstAsync(ct);
            outbox.Enqueue(EmailTemplates.PasswordReset(user.Email!, user.DisplayName,
                AccountTokens.Link(urls.Value.PublicUrl, "reset-password", user.Email!, token), salon, user.Language));
            await db.SaveChangesAsync(ct);
        }

        return TypedResults.Accepted((string?)null);
    }

    internal static async Task<Results<NoContent, ValidationProblem>> ResetPasswordAsync(
        ResetPasswordRequest request, UserManager<AppUser> users)
    {
        var user = await users.FindByEmailAsync(request.Email);
        var token = AccountTokens.Decode(request.Token);
        if (user is null || token is null)
        {
            return InvalidLink();
        }

        var result = await users.ResetPasswordAsync(user, token, request.NewPassword);
        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code == "InvalidToken") ? InvalidLink() : Errors(result);
        }

        await users.ResetAccessFailedCountAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        return TypedResults.NoContent();
    }

    /// <summary>Sets the first password for an invited staff member and signs them in.</summary>
    internal static async Task<Results<Ok<CurrentUserResponse>, ValidationProblem>> AcceptInvitationAsync(
        AcceptInvitationRequest request, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var user = await users.FindByEmailAsync(request.Email);
        var token = AccountTokens.Decode(request.Token);
        if (user is null || token is null || user.EmailConfirmed
            || !await users.VerifyUserTokenAsync(user, TokenOptions.DefaultProvider, AccountTokens.InvitationPurpose, token))
        {
            return InvalidLink();
        }

        var result = await users.AddPasswordAsync(user, request.Password);
        if (!result.Succeeded)
        {
            return Errors(result);
        }

        user.EmailConfirmed = true;
        await users.UpdateAsync(user);
        await users.UpdateSecurityStampAsync(user); // the invitation link stops working
        await signIn.SignInAsync(user, isPersistent: false);
        var roles = await users.GetRolesAsync(user);
        return TypedResults.Ok(new CurrentUserResponse(user.Id, user.Email!, user.DisplayName, [.. roles], user.StaffMemberId));
    }

    private static ValidationProblem InvalidLink() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["token"] = ["This link is invalid or has expired. Ask for a new one."],
        });

    private static ValidationProblem Errors(IdentityResult result) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["password"] = [.. result.Errors.Select(e => e.Description)],
        });
}
