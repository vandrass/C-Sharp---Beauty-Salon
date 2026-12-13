namespace BeautySalon.Domain.Common;

/// <summary>Languages the app and its emails are available in (ADR 0013): two-letter ISO 639-1 codes.</summary>
public static class Languages
{
    public const string English = "en";
    public const string Hebrew = "he";
    public const string Russian = "ru";
    public const string Default = English;
    public const int MaxLength = 2;

    public static IReadOnlyList<string> Supported { get; } = [English, Hebrew, Russian];

    /// <summary>Normalizes "HE" or " he " to "he"; empty means "no preference" (null).</summary>
    public static string? Optional(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var code = value.Trim().ToLowerInvariant();
        return Supported.Contains(code)
            ? code
            : throw new DomainException("language.unsupported", "Choose English, Hebrew or Russian.");
    }

    public static string Required(string? value) =>
        Optional(value) ?? throw new DomainException("language.unsupported", "Choose English, Hebrew or Russian.");
}
