namespace BeautySalon.Infrastructure.Email;

/// <summary>
/// A message to deliver later (transactional outbox). It is saved in the same transaction as the business change
/// that caused it, so an email is sent if and only if that change was committed.
/// </summary>
public sealed class OutboxMessage
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Type { get; set; } = OutboxMessageTypes.Email;

    /// <summary>JSON payload (for emails: <see cref="EmailMessage"/>).</summary>
    public string Payload { get; set; } = "{}";

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? SentAt { get; set; }

    /// <summary>Set when all attempts failed (dead letter).</summary>
    public DateTimeOffset? FailedAt { get; set; }

    public string? LastError { get; set; }
}

public static class OutboxMessageTypes
{
    public const string Email = "email";
}

/// <summary>An email to send. Attachments are references rendered at send time (keeps the outbox small).</summary>
public sealed record EmailMessage(
    string To,
    string? ToName,
    string Subject,
    string Html,
    string Text,
    IReadOnlyList<EmailAttachmentRef>? Attachments = null);

public sealed record EmailAttachmentRef(string Kind, Guid Id, string FileName);

public static class AttachmentKinds
{
    public const string InvoicePdf = "invoice-pdf";
}
