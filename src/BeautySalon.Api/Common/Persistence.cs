using BeautySalon.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Common;

internal static class PersistenceExtensions
{
    /// <summary>Optimistic concurrency: the save fails with 409 if the row changed since the client read <paramref name="version"/>.</summary>
    public static void ExpectVersion<T>(this DbContext db, T entity, uint version) where T : Entity =>
        db.Entry(entity).Property(e => e.Version).OriginalValue = version;

    /// <summary>Escapes LIKE wildcards so user input is matched literally.</summary>
    public static string LikeContains(string value) =>
        "%" + value.Replace("\\", "\\\\", StringComparison.Ordinal)
                   .Replace("%", "\\%", StringComparison.Ordinal)
                   .Replace("_", "\\_", StringComparison.Ordinal) + "%";
}
