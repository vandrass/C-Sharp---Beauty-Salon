using System.ComponentModel.DataAnnotations;
using BeautySalon.Api.Auth;
using BeautySalon.Domain.Identity;
using BeautySalon.Infrastructure.Email;
using BeautySalon.Infrastructure.Identity;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BeautySalon.Api.Features.Staff;

public sealed record InviteStaffRequest([property: Required, EmailAddress, StringLength(254)] string Email, [property: Required] string Role);

/// <summary>Login account linked to a staff member. Status: None, Invited (link sent, no password yet) or Active.</summary>
public sealed record StaffAccountResponse(string Status, string? Email, string? Role);

public static class InvitationEndpoints
{
    public static IEndpointRouteBuilder MapInvitationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/staff/{staffId:guid}/account").WithTags("Staff").RequireAuthorization(Policies.StaffManage);
        group.MapGet("/", GetAsync).WithName("GetStaffAccount");
        group.MapPost("/invite", InviteAsync).WithName("InviteStaffMember");
        return app;
    }

    internal static async Task<Ok<StaffAccountResponse>> GetAsync(Guid staffId, UserManager<AppUser> users, CancellationToken ct)
    {
        var user = await users.Users.FirstOrDefaultAsync(u => u.StaffMemberId == staffId, ct);
        if (user is null)
        {
            return TypedResults.Ok(new StaffAccountResponse("None", null, null));
        }

        var role = (await users.GetRolesAsync(user)).FirstOrDefault();
        return TypedResults.Ok(new StaffAccountResponse(user.EmailConfirmed ? "Active" : "Invited", user.Email, role));
    }

    /// <summary>Creates the login (or resends the invitation) and emails a link to set a password.</summary>
    internal static async Task<Results<Ok<StaffAccountResponse>, NotFound, ProblemHttpResult>> InviteAsync(
        Guid staffId, InviteStaffRequest request, HttpContext http, AppDbContext db, UserManager<AppUser> users,
        IEmailOutbox outbox, IOptions<AppUrlOptions> urls, CancellationToken ct)
    {
        var member = await db.StaffMembers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == staffId, ct);
        if (member is null)
        {
            return TypedResults.NotFound();
        }

        if (member.IsArchived)
        {
            return Problem("staff.archived", "Restore this staff member before inviting them.");
        }

        if (!Roles.StaffRoles.Contains(request.Role))
        {
            return Problem("invite.invalid_role", $"Role must be one of: {string.Join(", ", Roles.StaffRoles)}.");
        }

        // Only an owner can hand out owner or manager rights.
        if (request.Role is Roles.Owner or Roles.Manager && !http.User.IsInRole(Roles.Owner))
        {
            return Problem("invite.role_not_allowed", "Only an owner can invite owners or managers.");
        }

        var email = request.Email.Trim().ToLowerInvariant();
        var user = await users.Users.FirstOrDefaultAsync(u => u.StaffMemberId == staffId, ct);
        var byEmail = await users.FindByEmailAsync(email);
        if (byEmail is not null && byEmail.Id != user?.Id)
        {
            return TypedResults.Problem("This email already belongs to another account.", statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?> { ["code"] = "invite.email_taken" });
        }

        if (user is { EmailConfirmed: true })
        {
            return TypedResults.Problem("This staff member already has an active account.", statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?> { ["code"] = "invite.already_active" });
        }

        if (user is null)
        {
            user = new AppUser { UserName = email, Email = email, DisplayName = member.FullName, StaffMemberId = staffId };
            var created = await users.CreateAsync(user); // no password until the invitation is accepted
            if (!created.Succeeded)
            {
                return Problem("invite.failed", string.Join(" ", created.Errors.Select(e => e.Description)));
            }
        }
        else
        {
            user.Email = email;
            user.UserName = email;
            await users.UpdateAsync(user);
            await users.RemoveFromRolesAsync(user, await users.GetRolesAsync(user));
        }

        await users.AddToRoleAsync(user, request.Role);

        var token = await users.GenerateUserTokenAsync(user, TokenOptions.DefaultProvider, AccountTokens.InvitationPurpose);
        var salon = await db.SalonProfiles.AsNoTracking().FirstAsync(ct);
        var inviter = http.User.Identity?.Name ?? "The salon";
        outbox.Enqueue(EmailTemplates.StaffInvitation(email, member.FullName, request.Role, inviter,
            AccountTokens.Link(urls.Value.PublicUrl, "accept-invite", email, token), salon));
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(new StaffAccountResponse("Invited", email, request.Role));
    }

    private static ProblemHttpResult Problem(string code, string detail) =>
        TypedResults.Problem(detail, statusCode: StatusCodes.Status400BadRequest, extensions: new Dictionary<string, object?> { ["code"] = code });
}
