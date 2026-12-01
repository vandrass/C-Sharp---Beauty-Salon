using QuestPDF.Drawing;
using QuestPDF.Infrastructure;

namespace BeautySalon.Infrastructure.Documents;

/// <summary>One-time QuestPDF setup shared by every document: licence and embedded fonts.</summary>
internal static class PdfSetup
{
    // Both fonts are embedded (Documents/Fonts, SIL Open Font License), so output doesn't depend on the server's fonts.
    public const string LatinFont = "Lato";

    /// <summary>Fallback for characters Lato lacks, e.g. Hebrew names (shaped right-to-left).</summary>
    public const string HebrewFont = "Noto Sans Hebrew";

    private static readonly Lazy<bool> Done = new(() =>
    {
        // Free for individuals and businesses under USD 1M annual revenue: https://www.questpdf.com/license/
        QuestPDF.Settings.License = LicenseType.Community;

        var assembly = typeof(PdfSetup).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)))
        {
            using var font = assembly.GetManifestResourceStream(name)!;
            FontManager.RegisterFontFromStream(font);
        }

        return true;
    });

    public static void Ensure() => _ = Done.Value;
}
