using System.Globalization;
using BeautySalon.Domain.Billing;
using BeautySalon.Domain.Settings;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BeautySalon.Infrastructure.Documents;

/// <summary>Renders an issued invoice as a "Tax invoice / receipt" PDF (A4).</summary>
public static class InvoicePdf
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    // Both fonts are embedded (Documents/Fonts, SIL Open Font License), so output doesn't depend on the server's fonts.
    private const string LatinFont = "Lato";

    /// <summary>Fallback for characters Lato lacks, e.g. Hebrew customer names (shaped right-to-left).</summary>
    private const string HebrewFont = "Noto Sans Hebrew";

    static InvoicePdf()
    {
        // Free for individuals and businesses under USD 1M annual revenue: https://www.questpdf.com/license/
        QuestPDF.Settings.License = LicenseType.Community;

        var assembly = typeof(InvoicePdf).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)))
        {
            using var font = assembly.GetManifestResourceStream(name)!;
            FontManager.RegisterFontFromStream(font);
        }
    }

    /// <param name="toLocal">Converts stored UTC instants to the salon's wall-clock time.</param>
    public static byte[] Render(Invoice invoice, SalonProfile salon, Func<DateTimeOffset, DateTimeOffset> toLocal)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(salon);
        ArgumentNullException.ThrowIfNull(toLocal);
        var issuedLocal = toLocal(invoice.IssuedAt ?? invoice.CreatedAt);

        string Money(decimal amount) => $"{amount.ToString("N2", Culture)} {invoice.Currency}";

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(t => t.FontSize(10).FontColor(Colors.Grey.Darken4).FontFamily(LatinFont, HebrewFont));

            page.Header().Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text(salon.Name).FontSize(20).SemiBold().FontColor("#B0004A");
                    if (salon.Address is { } address)
                    {
                        col.Item().Text(address);
                    }

                    var contact = string.Join("  ·  ", new[] { salon.Phone, salon.Email }.Where(x => x is not null));
                    if (contact.Length > 0)
                    {
                        col.Item().Text(contact);
                    }

                    if (salon.BusinessId is { } businessId)
                    {
                        col.Item().Text($"Business ID: {businessId}");
                    }
                });

                row.ConstantItem(200).AlignRight().Column(col =>
                {
                    col.Item().AlignRight().Text(invoice.Status == InvoiceStatus.Void ? "VOID" : "Tax invoice / receipt")
                        .FontSize(14).SemiBold();
                    col.Item().AlignRight().Text($"No. {invoice.Number}").FontSize(12);
                    col.Item().AlignRight().Text($"Date: {issuedLocal.ToString("dd/MM/yyyy HH:mm", Culture)}");
                });
            });

            page.Content().PaddingVertical(20).Column(col =>
            {
                col.Spacing(12);
                col.Item().Background(Colors.Grey.Lighten4).Padding(10).Column(c =>
                {
                    c.Item().Text("Bill to").SemiBold();
                    c.Item().Text(invoice.CustomerName);
                    var contact = string.Join("  ·  ", new[] { invoice.CustomerPhone, invoice.CustomerEmail }.Where(x => x is not null));
                    if (contact.Length > 0)
                    {
                        c.Item().Text(contact);
                    }
                });

                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(4);
                        c.RelativeColumn(2);
                        c.RelativeColumn(2);
                        c.RelativeColumn(2);
                    });

                    static IContainer Head(IContainer c) => c.BorderBottom(1).BorderColor(Colors.Grey.Medium).PaddingVertical(4);
                    static IContainer Cell(IContainer c) => c.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(5);

                    table.Header(h =>
                    {
                        h.Cell().Element(Head).Text("Service").SemiBold();
                        h.Cell().Element(Head).Text("Date").SemiBold();
                        h.Cell().Element(Head).Text("Staff").SemiBold();
                        h.Cell().Element(Head).AlignRight().Text("Amount").SemiBold();
                    });

                    foreach (var line in invoice.Lines)
                    {
                        table.Cell().Element(Cell).Text(line.Quantity > 1 ? $"{line.Description} × {line.Quantity}" : line.Description);
                        table.Cell().Element(Cell).Text(line.ServiceDate?.ToString("dd/MM/yyyy", Culture) ?? "");
                        table.Cell().Element(Cell).Text(line.StaffName ?? "");
                        table.Cell().Element(Cell).AlignRight().Text(Money(line.Amount));
                    }
                });

                col.Item().AlignRight().Width(240).Column(totals =>
                {
                    void Row(string label, string value, bool bold = false)
                    {
                        totals.Item().Row(r =>
                        {
                            var l = r.RelativeItem().Text(label);
                            var v = r.ConstantItem(110).AlignRight().Text(value);
                            if (bold)
                            {
                                l.SemiBold().FontSize(12);
                                v.SemiBold().FontSize(12);
                            }
                        });
                    }

                    Row("Subtotal", Money(invoice.Subtotal));
                    if (invoice.DiscountAmount > 0)
                    {
                        var label = invoice.DiscountType == DiscountType.Percent
                            ? $"Discount ({invoice.DiscountValue.ToString("0.##", Culture)}%)"
                            : "Discount";
                        Row(label, "-" + Money(invoice.DiscountAmount));
                    }

                    Row("Amount before VAT", Money(invoice.NetAmount));
                    Row($"VAT {invoice.TaxPercent.ToString("0.##", Culture)}%", Money(invoice.TaxAmount));
                    totals.Item().PaddingTop(4).BorderTop(1).BorderColor(Colors.Grey.Medium);
                    Row("Total", Money(invoice.Total), bold: true);
                });

                if (invoice.Payments.Count > 0)
                {
                    col.Item().Column(p =>
                    {
                        p.Item().Text("Payments").SemiBold();
                        foreach (var payment in invoice.Payments)
                        {
                            var reference = payment.Reference is null ? "" : $" ({payment.Reference})";
                            p.Item().Text($"{toLocal(payment.PaidAt).ToString("dd/MM/yyyy", Culture)}  {payment.Method}{reference}: {Money(payment.Amount)}");
                        }

                        foreach (var refund in invoice.Refunds)
                        {
                            p.Item().Text($"{toLocal(refund.RefundedAt).ToString("dd/MM/yyyy", Culture)}  Refund ({refund.Method}): -{Money(refund.Amount)} ({refund.Reason})")
                                .FontColor(Colors.Red.Darken2);
                        }

                        p.Item().Text(invoice.Balance == 0 ? "Paid in full." : $"Balance due: {Money(invoice.Balance)}").SemiBold();
                    });
                }

                if (invoice.Status == InvoiceStatus.Void)
                {
                    col.Item().Text($"This invoice was voided{(invoice.VoidReason is null ? "" : $": {invoice.VoidReason}")}.")
                        .FontColor(Colors.Red.Darken2).SemiBold();
                }
            });

            page.Footer().Column(f =>
            {
                if (salon.ReceiptFooter is { } footer)
                {
                    f.Item().AlignCenter().Text(footer).Italic();
                }

                f.Item().AlignCenter().Text(t =>
                {
                    t.Span("Page ");
                    t.CurrentPageNumber();
                    t.Span(" of ");
                    t.TotalPages();
                });
            });
        })).GeneratePdf();
    }
}
