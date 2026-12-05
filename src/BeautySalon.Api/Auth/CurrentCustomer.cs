using System.Security.Claims;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Auth;

/// <summary>Finds the customer record linked to the signed-in client-portal account (set when the email is confirmed).</summary>
public static class CurrentCustomer
{
    public static async Task<Guid?> IdAsync(HttpContext http, AppDbContext db, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(db);
        if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return null;
        }

        return await db.Users.Where(u => u.Id == userId).Select(u => u.CustomerId).FirstOrDefaultAsync(ct);
    }
}
