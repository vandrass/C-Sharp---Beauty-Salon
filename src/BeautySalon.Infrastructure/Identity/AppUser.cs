using Microsoft.AspNetCore.Identity;

namespace BeautySalon.Infrastructure.Identity;

/// <summary>
/// Application user: a staff account, or a customer of the client portal (role Customer, ADR 0011).
/// Passwords are hashed by ASP.NET Core Identity (PBKDF2), not MD5.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public AppUser() => Id = Guid.CreateVersion7();

    public string DisplayName { get; set; } = string.Empty;

    /// <summary>The staff member this login belongs to (set for invited staff; null for the seeded owner).</summary>
    public Guid? StaffMemberId { get; set; }

    /// <summary>The customer record of a client-portal account, linked when the email address is confirmed.</summary>
    public Guid? CustomerId { get; set; }

    /// <summary>The language the user last chose in the app; account emails (password reset) use it. Null: the salon's.</summary>
    public string? Language { get; set; }
}
