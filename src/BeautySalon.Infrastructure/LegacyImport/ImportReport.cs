using System.Globalization;
using System.Text;

namespace BeautySalon.Infrastructure.LegacyImport;

/// <param name="Legacy">Rows in the dump.</param>
/// <param name="Imported">New records created in this run.</param>
/// <param name="Matched">Linked to a record that already existed in the new app (same name, email or phone).</param>
/// <param name="AlreadyImported">Imported by an earlier run (nothing to do).</param>
/// <param name="Skipped">Not imported; see the issues for why.</param>
public sealed record TableCount(string Table, int Legacy, int Imported, int Matched, int AlreadyImported, int Skipped);

/// <summary>Revenue per month: legacy receipt totals vs the imported legacy invoices in the new database.</summary>
public sealed record MonthRevenue(string Month, decimal Legacy, decimal Imported)
{
    public decimal Difference => Imported - Legacy;
}

public static class IssueKinds
{
    public const string Skipped = "skipped";
    public const string Adjusted = "adjusted";
    public const string Info = "info";
}

public sealed record ImportIssue(string Table, string Key, string Kind, string Message);

/// <summary>Reconciliation report (backlog E7-3): what was imported, what wasn't and why, and whether money adds up.</summary>
public sealed record ImportReport(
    string Source,
    bool DryRun,
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    IReadOnlyList<TableCount> Tables,
    IReadOnlyList<MonthRevenue> Revenue,
    IReadOnlyList<ImportIssue> Issues)
{
    public decimal LegacyRevenue => Revenue.Sum(r => r.Legacy);
    public decimal ImportedRevenue => Revenue.Sum(r => r.Imported);

    /// <summary>Ready for go-live when every receipt's money arrived and nothing was skipped.</summary>
    public bool Balanced => Revenue.All(r => r.Difference == 0) && Tables.All(t => t.Skipped == 0);

    public string ToMarkdown()
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine(c, $"# Legacy import {(DryRun ? "(dry run, nothing saved)" : "report")}");
        sb.AppendLine();
        sb.AppendLine(c, $"Source: `{Source}` · {StartedAt:yyyy-MM-dd HH:mm} UTC · {(Balanced ? "**balanced** ✅" : "**needs review** ⚠️")}");
        sb.AppendLine();
        sb.AppendLine("## Rows");
        sb.AppendLine();
        sb.AppendLine("| Table | Legacy | Imported | Matched existing | Already imported | Skipped |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|");
        foreach (var t in Tables)
        {
            sb.AppendLine(c, $"| {t.Table} | {t.Legacy} | {t.Imported} | {t.Matched} | {t.AlreadyImported} | {t.Skipped} |");
        }

        sb.AppendLine();
        sb.AppendLine("## Revenue by month (receipts, VAT included)");
        sb.AppendLine();
        sb.AppendLine("| Month | Old app | New app | Difference |");
        sb.AppendLine("|---|---:|---:|---:|");
        foreach (var r in Revenue)
        {
            sb.AppendLine(c, $"| {r.Month} | {r.Legacy:N2} | {r.Imported:N2} | {r.Difference:N2} |");
        }

        sb.AppendLine(c, $"| **Total** | **{LegacyRevenue:N2}** | **{ImportedRevenue:N2}** | **{ImportedRevenue - LegacyRevenue:N2}** |");
        if (Issues.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("## Issues");
            sb.AppendLine();
            sb.AppendLine("| Table | Row | Kind | Detail |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var i in Issues)
            {
                sb.AppendLine(c, $"| {i.Table} | {Cell(i.Key)} | {i.Kind} | {Cell(i.Message)} |");
            }
        }

        return sb.ToString();
    }

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal);
}
