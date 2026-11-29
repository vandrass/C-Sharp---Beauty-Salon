using System.Net.Mail;
using System.Text;

namespace BeautySalon.Domain.Common;

/// <summary>Small validation helpers shared by entities. Each failure throws a <see cref="DomainException"/> with a stable code.</summary>
public static class Guard
{
    public static string RequiredText(string? value, int maxLength, string code, string label)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainException($"{code}_required", $"{label} is required.");
        }

        if (trimmed.Length > maxLength)
        {
            throw new DomainException($"{code}_too_long", $"{label} must be at most {maxLength} characters.");
        }

        return trimmed;
    }

    public static string? OptionalText(string? value, int maxLength, string code, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > maxLength
            ? throw new DomainException($"{code}_too_long", $"{label} must be at most {maxLength} characters.")
            : trimmed;
    }

    /// <summary>Keeps a leading "+" and digits only, e.g. "050-123 4567" → "0501234567". 7–15 digits (E.164 max).</summary>
    public static string? OptionalPhone(string? value, string code)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        var sb = new StringBuilder(trimmed.Length);
        if (trimmed.StartsWith('+'))
        {
            sb.Append('+');
        }

        foreach (var c in trimmed)
        {
            if (char.IsAsciiDigit(c))
            {
                sb.Append(c);
            }
            else if (c is not (' ' or '-' or '(' or ')' or '.' or '+'))
            {
                throw new DomainException($"{code}_invalid", "Phone number may contain only digits, spaces, dashes, brackets and a leading +.");
            }
        }

        var digits = sb.Length - (sb.Length > 0 && sb[0] == '+' ? 1 : 0);
        return digits is < 7 or > 15
            ? throw new DomainException($"{code}_invalid", "Phone number must have 7 to 15 digits.")
            : sb.ToString();
    }

    public static string? OptionalEmail(string? value, string code)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > 254 || !MailAddress.TryCreate(trimmed, out var address) || address.Address != trimmed || !trimmed.Contains('.', StringComparison.Ordinal))
        {
            throw new DomainException($"{code}_invalid", "Email address is not valid.");
        }

        return trimmed.ToLowerInvariant();
    }
}
