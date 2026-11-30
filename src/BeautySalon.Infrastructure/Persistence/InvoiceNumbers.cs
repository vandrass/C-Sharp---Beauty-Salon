using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Infrastructure.Persistence;

public static class InvoiceNumbers
{
    /// <summary>
    /// Reserves the next number for <paramref name="year"/>. Must run inside the transaction that issues the invoice:
    /// the upsert locks the counter row until commit (concurrent issues wait), and a rollback also rolls back the
    /// counter, so numbers have no gaps.
    /// </summary>
    public static async Task<int> NextAsync(AppDbContext db, int year, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Invoice numbers must be reserved inside a transaction.");
        }

        var next = await db.Database.SqlQuery<int>($"""
            INSERT INTO invoice_counters (year, last_number) VALUES ({year}, 1)
            ON CONFLICT (year) DO UPDATE SET last_number = invoice_counters.last_number + 1
            RETURNING last_number AS "Value"
            """).ToListAsync(ct);
        return next.Single();
    }
}
