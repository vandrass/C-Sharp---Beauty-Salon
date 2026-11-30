using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace BeautySalon.Api.Auth;

/// <summary>Identity tokens contain characters that are unsafe in URLs; links carry them Base64Url-encoded.</summary>
internal static class AccountTokens
{
    public const string InvitationPurpose = "StaffInvitation";

    public static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    public static string? Decode(string encoded)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encoded));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public static string Link(string publicUrl, string path, string email, string token) =>
        $"{publicUrl.TrimEnd('/')}/{path}?email={Uri.EscapeDataString(email)}&token={Encode(token)}";
}
