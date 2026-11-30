using Microsoft.AspNetCore.Identity;

namespace BeautySalon.Infrastructure.Identity;

/// <summary>Application user (staff account). Passwords are hashed by ASP.NET Core Identity (PBKDF2), not MD5.</summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public AppUser() => Id = Guid.CreateVersion7();

    public string DisplayName { get; set; } = string.Empty;
}
