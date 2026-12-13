using System.Security.Claims;
using System.Text.Json;
using BeautySalon.Api.Auth;
using BeautySalon.Domain.Common;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Identity;
using BeautySalon.Infrastructure.Email;
using BeautySalon.Infrastructure.Identity;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BeautySalon.Api.Features.Portal;

/// <summary>
/// Client-portal accounts (backlog E8-2/E8-3, ADR 0011). Sign-up never reveals whether an email is registered:
/// it always answers 202 and the email says what to do next. The account is linked to a customer record only when
/// the address is confirmed, so nobody can claim someone else's visit history.
/// </summary>
public static class PortalAccountEndpoints
{
    /// <summary>Sign-up details kept on the unconfirmed account until the email is confirmed.</summary>
    private const string PendingClaim = "portal_signup";

    public static IEndpointRouteBuilder MapPortalAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/portal").WithTags("Client portal").AllowAnonymous().RequireRateLimiting(AuthEndpoints.LoginRateLimitPolicy);
        group.MapPost("/sign-up", SignUpAsync).WithName("PortalSignUp");
        group.MapPost("/confirm-email", ConfirmEmailAsync).WithName("PortalConfirmEmail");
        group.MapPost("/resend-confirmation", ResendAsync).WithName("PortalResendConfirmation");
        return app;
    }

    internal static async Task<Results<Accepted, ValidationProblem>> SignUpAsync(
        SignUpRequest request, UserManager<AppUser> users, AppDbContext db, IEmailOutbox outbox, IOptions<AppUrlOptions> urls,
        CancellationToken ct)
    {
        // Validate everything first, so the answer doesn't depend on whether the account exists.
        string? phone;
        string email;
        string? language;
        try
        {
            phone = Guard.OptionalPhone(request.Phone, "customer.phone");
            email = Guard.OptionalEmail(request.Email, "customer.email") ?? throw new DomainException("customer.email", "Enter your email.");
            language = Languages.Optional(request.Language);
        }
        catch (DomainException e)
        {
            var field = e.Code switch { "customer.phone" => "phone", "language.unsupported" => "language", _ => "email" };
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [e.Message] });
        }

        var candidate = new AppUser
        {
            UserName = email,
            Email = email,
            DisplayName = $"{request.FirstName.Trim()} {request.LastName.Trim()}",
            Language = language,
        };
        var passwordErrors = new List<string>();
        foreach (var validator in users.PasswordValidators)
        {
            var check = await validator.ValidateAsync(users, candidate, request.Password);
            passwordErrors.AddRange(check.Errors.Select(e => e.Description));
        }

        if (passwordErrors.Count > 0)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["password"] = [.. passwordErrors] });
        }

        var salon = await db.SalonProfiles.AsNoTracking().FirstAsync(ct);
        var publicUrl = urls.Value.PublicUrl.TrimEnd('/');
        var existing = await users.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (existing.EmailConfirmed)
            {
                outbox.Enqueue(EmailTemplates.AccountAlreadyExists(email, existing.DisplayName, $"{publicUrl}/login", $"{publicUrl}/forgot-password", salon, language ?? existing.Language));
            }
            else if (await users.IsInRoleAsync(existing, Roles.Customer))
            {
                await SendConfirmationAsync(existing, users, outbox, publicUrl, salon); // signed up before but never confirmed
            }

            await db.SaveChangesAsync(ct);
            return TypedResults.Accepted((string?)null);
        }

        var created = await users.CreateAsync(candidate, request.Password);
        if (!created.Succeeded)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["email"] = [.. created.Errors.Select(e => e.Description)] });
        }

        await users.AddToRoleAsync(candidate, Roles.Customer);
        var pending = new PendingSignUp(request.FirstName.Trim(), request.LastName.Trim(), phone, request.MarketingConsent);
        await users.AddClaimAsync(candidate, new Claim(PendingClaim, JsonSerializer.Serialize(pending)));
        await SendConfirmationAsync(candidate, users, outbox, publicUrl, salon);
        await db.SaveChangesAsync(ct);
        return TypedResults.Accepted((string?)null);
    }

    /// <summary>Confirms the address, links (or creates) the customer record and signs the customer in.</summary>
    internal static async Task<Results<Ok<CurrentUserResponse>, ValidationProblem>> ConfirmEmailAsync(
        ConfirmEmailRequest request, UserManager<AppUser> users, SignInManager<AppUser> signIn, AppDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email);
        var token = AccountTokens.Decode(request.Token);
        if (user is null || token is null || !await users.IsInRoleAsync(user, Roles.Customer))
        {
            return InvalidLink();
        }

        if (!user.EmailConfirmed)
        {
            var result = await users.ConfirmEmailAsync(user, token);
            if (!result.Succeeded)
            {
                return InvalidLink();
            }
        }

        if (user.CustomerId is null)
        {
            var claims = await users.GetClaimsAsync(user);
            var claim = claims.FirstOrDefault(c => c.Type == PendingClaim);
            var pending = claim is null ? null : JsonSerializer.Deserialize<PendingSignUp>(claim.Value);
            var names = user.DisplayName.Split(' ', 2);
            pending ??= new PendingSignUp(names[0], names.Length > 1 ? names[1] : names[0], null, false);

            user.CustomerId = (await LinkCustomerAsync(db, user.Email!, pending, user.Language, clock, ct)).Id;
            await users.UpdateAsync(user);
            if (claim is not null)
            {
                await users.RemoveClaimAsync(user, claim);
            }
        }

        await signIn.SignInAsync(user, isPersistent: false);
        return TypedResults.Ok(await AuthEndpoints.ToResponseAsync(user, users));
    }

    /// <summary>Always 202 (no account enumeration). Sends a new link only to unconfirmed customer accounts.</summary>
    internal static async Task<Accepted> ResendAsync(
        ResendConfirmationRequest request, UserManager<AppUser> users, AppDbContext db, IEmailOutbox outbox, IOptions<AppUrlOptions> urls,
        CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is { EmailConfirmed: false } && await users.IsInRoleAsync(user, Roles.Customer))
        {
            var salon = await db.SalonProfiles.AsNoTracking().FirstAsync(ct);
            await SendConfirmationAsync(user, users, outbox, urls.Value.PublicUrl.TrimEnd('/'), salon);
            await db.SaveChangesAsync(ct);
        }

        return TypedResults.Accepted((string?)null);
    }

    /// <summary>
    /// The confirmed address matches a customer the salon already knows (not anonymized, not linked to another account):
    /// link it, so the customer sees their history. Otherwise a new customer record is created.
    /// </summary>
    private static async Task<Customer> LinkCustomerAsync(
        AppDbContext db, string email, PendingSignUp pending, string? language, TimeProvider clock, CancellationToken ct)
    {
        var normalized = email.ToLowerInvariant();
        var existing = await db.Customers
            .Where(c => c.Email == normalized && c.AnonymizedAt == null && !db.Users.Any(u => u.CustomerId == c.Id))
            .OrderBy(c => c.ArchivedAt != null).ThenBy(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (existing is not null)
        {
            if (existing.IsArchived)
            {
                existing.Restore(clock); // they're back
            }

            if (pending.MarketingConsent && !existing.MarketingConsent)
            {
                existing.Update(new CustomerDetails(existing.FirstName, existing.LastName, existing.Phone, existing.Email,
                    existing.BirthDate, existing.Notes, MarketingConsent: true), clock);
            }

            if (language is not null)
            {
                existing.SetPreferredLanguage(language, clock); // the customer's own choice wins over the salon's guess
            }

            await db.SaveChangesAsync(ct);
            return existing;
        }

        var customer = Customer.Create(
            new CustomerDetails(pending.FirstName, pending.LastName, pending.Phone, normalized, null, null, pending.MarketingConsent), clock);
        customer.SetPreferredLanguage(language, clock);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);
        return customer;
    }

    private static async Task SendConfirmationAsync(AppUser user, UserManager<AppUser> users, IEmailOutbox outbox, string publicUrl, Domain.Settings.SalonProfile salon)
    {
        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        outbox.Enqueue(EmailTemplates.ConfirmEmail(user.Email!, user.DisplayName, AccountTokens.Link(publicUrl, "confirm-email", user.Email!, token), salon, user.Language));
    }

    private static ValidationProblem InvalidLink() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["token"] = ["This link is invalid or has expired. Sign in to get a new one."],
        });

    private sealed record PendingSignUp(string FirstName, string LastName, string? Phone, bool MarketingConsent);
}
