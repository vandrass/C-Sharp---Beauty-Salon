using System.Collections.Concurrent;
using BeautySalon.Infrastructure.Email;
using MimeKit;

namespace BeautySalon.IntegrationTests;

/// <summary>Collects sent emails in memory. Addresses starting with "fail" simulate an SMTP failure.</summary>
public sealed class CapturingEmailTransport : IEmailTransport
{
    private readonly ConcurrentQueue<MimeMessage> _sent = new();

    public Task SendAsync(MimeMessage message, CancellationToken ct)
    {
        if (message.To.Mailboxes.Any(m => m.Address.StartsWith("fail", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Simulated SMTP failure");
        }

        _sent.Enqueue(message);
        return Task.CompletedTask;
    }

    /// <summary>Waits until an email to <paramref name="to"/> matching <paramref name="predicate"/> arrives.</summary>
    public async Task<MimeMessage> WaitForAsync(string to, Func<MimeMessage, bool>? predicate = null, int timeoutSeconds = 15)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (DateTime.UtcNow < deadline)
        {
            var match = _sent.FirstOrDefault(m =>
                m.To.Mailboxes.Any(a => a.Address.Equals(to, StringComparison.OrdinalIgnoreCase)) && (predicate?.Invoke(m) ?? true));
            if (match is not null)
            {
                return match;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"No email to {to} within {timeoutSeconds}s.");
    }

    public IReadOnlyCollection<MimeMessage> Sent => [.. _sent];

    public bool AnySentTo(string to) => _sent.Any(m => m.To.Mailboxes.Any(a => a.Address.Equals(to, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Extracts the token query parameter from the first link in the email's text body.</summary>
    public static (string Email, string Token) LinkParameters(MimeMessage message)
    {
        var text = message.TextBody ?? string.Empty;
        var start = text.IndexOf("http", StringComparison.Ordinal);
        var end = text.IndexOfAny([' ', '\n', '\r'], start);
        var uri = new Uri(end < 0 ? text[start..] : text[start..end]);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);
        return (query["email"].ToString(), query["token"].ToString());
    }
}
