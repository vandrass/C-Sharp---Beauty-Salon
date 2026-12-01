using System.Globalization;
using System.Text;
using BeautySalon.Domain.Reporting;
using BeautySalon.Infrastructure.Reporting;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;

namespace BeautySalon.Infrastructure.Documents;

/// <summary>Revenue report as CSV, Excel (.xlsx) or PDF. Same three tables in each: periods, services, staff.</summary>
public static class RevenueReportExport
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public static string FileName(RevenueReport report, string extension)
    {
        ArgumentNullException.ThrowIfNull(report);
        return $"revenue-{report.From:yyyy-MM-dd}-to-{report.To:yyyy-MM-dd}.{extension}";
    }

    /// <summary>UTF-8 with BOM so Excel shows Hebrew correctly; blank line between sections.</summary>
    public static byte[] Csv(RevenueReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var sb = new StringBuilder();
        void Row(params string[] cells) => sb.AppendLine(string.Join(',', cells.Select(Escape)));
        string Money(decimal value) => value.ToString("0.00", Culture);

        Row(PeriodHeader(report.Grouping), "Invoices", $"Revenue ({report.Currency})");
        foreach (var p in report.Periods)
        {
            Row(p.Start.ToString("yyyy-MM-dd", Culture), p.Invoices.ToString(Culture), Money(p.Revenue));
        }

        Row("Total", report.Invoices.ToString(Culture), Money(report.Revenue));
        foreach (var (title, rows) in Breakdowns(report))
        {
            sb.AppendLine();
            Row(title, "Count", $"Revenue ({report.Currency})");
            foreach (var r in rows)
            {
                Row(r.Name, r.Count.ToString(Culture), Money(r.Revenue));
            }
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    public static byte[] Xlsx(RevenueReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        using var workbook = new XLWorkbook();

        var periods = workbook.AddWorksheet("Revenue");
        periods.Cell(1, 1).Value = PeriodHeader(report.Grouping);
        periods.Cell(1, 2).Value = "Invoices";
        periods.Cell(1, 3).Value = $"Revenue ({report.Currency})";
        var row = 2;
        foreach (var p in report.Periods)
        {
            periods.Cell(row, 1).Value = p.Start.ToDateTime(TimeOnly.MinValue);
            periods.Cell(row, 1).Style.DateFormat.Format = "yyyy-mm-dd";
            periods.Cell(row, 2).Value = p.Invoices;
            periods.Cell(row, 3).Value = p.Revenue;
            row++;
        }

        periods.Cell(row, 1).Value = "Total";
        periods.Cell(row, 2).FormulaA1 = $"SUM(B2:B{row - 1})";
        periods.Cell(row, 3).FormulaA1 = $"SUM(C2:C{row - 1})";
        periods.Row(row).Style.Font.Bold = true;
        Finish(periods);

        foreach (var (title, rows) in Breakdowns(report))
        {
            var sheet = workbook.AddWorksheet(title);
            sheet.Cell(1, 1).Value = title;
            sheet.Cell(1, 2).Value = "Count";
            sheet.Cell(1, 3).Value = $"Revenue ({report.Currency})";
            var r = 2;
            foreach (var item in rows)
            {
                sheet.Cell(r, 1).Value = item.Name; // stored as text, never as a formula
                sheet.Cell(r, 2).Value = item.Count;
                sheet.Cell(r, 3).Value = item.Revenue;
                r++;
            }

            Finish(sheet);
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public static byte[] Pdf(RevenueReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        PdfSetup.Ensure();
        string Money(decimal value) => $"{value.ToString("N2", Culture)} {report.Currency}";

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(t => t.FontSize(10).FontColor(Colors.Grey.Darken4).FontFamily(PdfSetup.LatinFont, PdfSetup.HebrewFont));

            page.Header().Column(col =>
            {
                col.Item().Text(report.SalonName).FontSize(18).SemiBold().FontColor("#B0004A");
                col.Item().Text($"Revenue report · {report.From:d MMM yyyy} – {report.To:d MMM yyyy}");
                col.Item().PaddingTop(4).Text(text =>
                {
                    text.Span("Revenue ").SemiBold();
                    text.Span(Money(report.Revenue));
                    text.Span($"   ·   {report.Invoices} invoices   ·   refunded {Money(report.Refunded)}");
                });
            });

            page.Content().PaddingTop(16).Column(col =>
            {
                col.Spacing(18);
                col.Item().Element(c => Table(c, PeriodHeader(report.Grouping), "Invoices",
                    [.. report.Periods.Where(p => p.Invoices > 0).Select(p => (PeriodLabel(p.Start, report.Grouping), p.Invoices, Money(p.Revenue)))]));
                foreach (var (title, rows) in Breakdowns(report))
                {
                    col.Item().Element(c => Table(c, title, "Count", [.. rows.Select(r => (r.Name, r.Count, Money(r.Revenue)))]));
                }
            });

            page.Footer().AlignRight().Text(t =>
            {
                t.Span("Page ");
                t.CurrentPageNumber();
                t.Span(" of ");
                t.TotalPages();
            });
        })).GeneratePdf();
    }

    private static void Table(QuestPDF.Infrastructure.IContainer container, string first, string second, List<(string Name, int Count, string Revenue)> rows)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.RelativeColumn(3);
                c.RelativeColumn(1);
                c.RelativeColumn(2);
            });

            table.Header(h =>
            {
                h.Cell().BorderBottom(1).PaddingBottom(4).Text(first).SemiBold();
                h.Cell().BorderBottom(1).PaddingBottom(4).AlignRight().Text(second).SemiBold();
                h.Cell().BorderBottom(1).PaddingBottom(4).AlignRight().Text("Revenue").SemiBold();
            });

            if (rows.Count == 0)
            {
                table.Cell().ColumnSpan(3).PaddingVertical(4).Text("No revenue in this period.").Italic();
            }

            foreach (var (name, count, revenue) in rows)
            {
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).Text(name);
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).AlignRight().Text(count.ToString(Culture));
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).AlignRight().Text(revenue);
            }
        });
    }

    private static (string Title, IReadOnlyList<RevenueBreakdown> Rows)[] Breakdowns(RevenueReport report) =>
        [("Service", report.ByService), ("Staff member", report.ByStaff)];

    private static string PeriodLabel(DateOnly start, ReportGrouping grouping) => grouping switch
    {
        ReportGrouping.Month => start.ToString("MMMM yyyy", Culture),
        ReportGrouping.Week => start.ToString("d MMM yyyy", Culture),
        _ => start.ToString("ddd d MMM yyyy", Culture),
    };

    private static string PeriodHeader(ReportGrouping grouping) => grouping switch
    {
        ReportGrouping.Week => "Week starting",
        ReportGrouping.Month => "Month",
        _ => "Day",
    };

    private static void Finish(IXLWorksheet sheet)
    {
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Column(3).Style.NumberFormat.Format = "#,##0.00";
        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();
    }

    /// <summary>Quotes when needed and defuses spreadsheet formulas (CSV injection): =, +, -, @ at the start.</summary>
    internal static string Escape(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' && !decimal.TryParse(value, NumberStyles.Number, Culture, out _))
        {
            value = "'" + value;
        }

        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : value;
    }
}
