using BeautySalon.Domain.Billing;
using BeautySalon.Domain.Reporting;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Infrastructure.Reporting;

public sealed record RevenueReport(
    string SalonName,
    DateOnly From,
    DateOnly To,
    ReportGrouping Grouping,
    string Currency,
    decimal Revenue,
    decimal Refunded,
    int Invoices,
    IReadOnlyList<RevenuePeriod> Periods,
    IReadOnlyList<RevenueBreakdown> ByService,
    IReadOnlyList<RevenueBreakdown> ByStaff);

public sealed record RevenuePeriod(DateOnly Start, decimal Revenue, int Invoices);

/// <param name="Count">Services sold (invoice lines).</param>
public sealed record RevenueBreakdown(string Name, int Count, decimal Revenue);

/// <summary>
/// Revenue = issued invoices (not drafts, not void) by issue date, total minus refunds. Per service and per staff
/// member the invoice's revenue is shared over its lines (<see cref="Revenue.Allocate"/>), using the names snapshotted on
/// the invoice, so the breakdowns add up to the total (ADR 0009).
/// </summary>
public static class RevenueReports
{
    public const string OtherStaff = "(no staff member)";

    public static async Task<RevenueReport> BuildAsync(
        AppDbContext db, DateOnly from, DateOnly to, ReportGrouping grouping, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        var buckets = Revenue.Buckets(from, to, grouping);

        var invoices = await db.Invoices.AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.Issued && i.IssueDate >= from && i.IssueDate <= to)
            .Select(i => new
            {
                IssueDate = i.IssueDate!.Value,
                i.Total,
                i.RefundedAmount,
                Lines = i.Lines.Where(l => l.Active).Select(l => new { l.Description, l.StaffName, l.UnitPrice, l.Quantity }).ToList(),
            })
            .ToListAsync(ct);

        var salon = await db.SalonProfiles.AsNoTracking().Select(s => new { s.Name, s.Currency }).FirstOrDefaultAsync(ct);

        var periods = buckets.ToDictionary(b => b, _ => (Revenue: 0m, Invoices: 0));
        var byService = new Dictionary<string, (int Count, decimal Revenue)>(StringComparer.Ordinal);
        var byStaff = new Dictionary<string, (int Count, decimal Revenue)>(StringComparer.Ordinal);

        foreach (var invoice in invoices)
        {
            var revenue = Revenue.OfInvoice(invoice.Total, invoice.RefundedAmount);
            var bucket = Revenue.BucketStart(invoice.IssueDate, grouping);
            var p = periods[bucket];
            periods[bucket] = (p.Revenue + revenue, p.Invoices + 1);

            var shares = Revenue.Allocate(revenue, [.. invoice.Lines.Select(l => l.UnitPrice * l.Quantity)]);
            for (var i = 0; i < shares.Length; i++)
            {
                var line = invoice.Lines[i];
                Add(byService, line.Description, line.Quantity, shares[i]);
                Add(byStaff, line.StaffName ?? OtherStaff, line.Quantity, shares[i]);
            }
        }

        return new RevenueReport(
            salon?.Name ?? "Beauty Salon",
            from,
            to,
            grouping,
            salon?.Currency ?? "ILS",
            invoices.Sum(i => Revenue.OfInvoice(i.Total, i.RefundedAmount)),
            invoices.Sum(i => i.RefundedAmount),
            invoices.Count,
            [.. buckets.Select(b => new RevenuePeriod(b, periods[b].Revenue, periods[b].Invoices))],
            Sorted(byService),
            Sorted(byStaff));
    }

    private static void Add(Dictionary<string, (int Count, decimal Revenue)> map, string key, int count, decimal revenue)
    {
        map.TryGetValue(key, out var current);
        map[key] = (current.Count + count, current.Revenue + revenue);
    }

    private static List<RevenueBreakdown> Sorted(Dictionary<string, (int Count, decimal Revenue)> map) =>
        [.. map.Select(x => new RevenueBreakdown(x.Key, x.Value.Count, x.Value.Revenue))
            .OrderByDescending(x => x.Revenue).ThenBy(x => x.Name, StringComparer.Ordinal)];
}
