using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace BeautySalon.Api.Common;

/// <summary>
/// The Content-Security-Policy header (ADR 0014). Scripts run only from this origin, plus the inline scripts that the
/// Angular build itself put into <c>index.html</c>, allowed by their SHA-256 hash (computed once at startup, so a
/// new build needs no code change). An injected script, inline or from another site, is blocked by the browser.
/// </summary>
public static partial class ContentSecurityPolicy
{
    public const string HeaderName = "Content-Security-Policy";

    /// <summary>Builds the policy for the SPA in <paramref name="webRootPath"/> (no index.html: no inline scripts allowed).</summary>
    public static string Build(string? webRootPath)
    {
        var index = webRootPath is null ? null : Path.Combine(webRootPath, "index.html");
        var html = index is not null && File.Exists(index) ? File.ReadAllText(index) : string.Empty;
        return BuildFor(html);
    }

    /// <summary>
    /// <c>style-src 'unsafe-inline'</c>: Angular adds component styles and Material sets style attributes at runtime.
    /// CSS can't run code, so this keeps the protection that matters (scripts) without per-request nonces.
    /// </summary>
    public static string BuildFor(string indexHtml)
    {
        var scriptHashes = InlineScripts(indexHtml).Select(s => $" 'sha256-{Hash(s)}'");
        return string.Join("; ",
            "default-src 'self'",
            $"script-src 'self'{string.Concat(scriptHashes)}",
            "style-src 'self' 'unsafe-inline'",
            "img-src 'self' data:",
            "font-src 'self'",
            "connect-src 'self'",
            "object-src 'none'",
            "base-uri 'self'",
            "form-action 'self'",
            "frame-ancestors 'none'");
    }

    /// <summary>Whether a response gets the header: not the PDF viewer (it would break) and not the dev API explorer (CDN).</summary>
    public static bool AppliesTo(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return !context.Request.Path.StartsWithSegments("/scalar", StringComparison.OrdinalIgnoreCase)
            && context.Response.ContentType?.StartsWith("application/pdf", StringComparison.OrdinalIgnoreCase) != true;
    }

    private static IEnumerable<string> InlineScripts(string html) =>
        InlineScriptPattern().Matches(html).Select(m => m.Groups["body"].Value).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal);

    private static string Hash(string script) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script)));

    // <script> elements without a src attribute; their exact text is what the browser hashes.
    [GeneratedRegex(@"<script(?![^>]*\bsrc=)[^>]*>(?<body>.*?)</script>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex InlineScriptPattern();
}
