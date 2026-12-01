namespace BeautySalon.Infrastructure.Email;

public enum EmailMode
{
    /// <summary>Write .eml files to <see cref="EmailOptions.PickupDirectory"/> (development: open them in any mail app).</summary>
    Pickup,

    /// <summary>Send through an SMTP server (Mailpit locally, an email provider in production).</summary>
    Smtp,

    /// <summary>Don't send; messages are marked as skipped.</summary>
    Disabled,
}

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public EmailMode Mode { get; set; } = EmailMode.Pickup;
    public string FromAddress { get; set; } = "no-reply@salon.local";
    public string? FromName { get; set; }
    public string PickupDirectory { get; set; } = "mail-pickup";
    public SmtpOptions Smtp { get; set; } = new();

    /// <summary>How often the outbox is checked for messages to send.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);

    public int MaxAttempts { get; set; } = 5;
}

public sealed class SmtpOptions
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public bool UseStartTls { get; set; }
}

/// <summary>Where the app is reachable by users; used to build links in emails.</summary>
public sealed class AppUrlOptions
{
    public const string SectionName = "App";

    public string PublicUrl { get; set; } = "http://localhost:4200";
}
