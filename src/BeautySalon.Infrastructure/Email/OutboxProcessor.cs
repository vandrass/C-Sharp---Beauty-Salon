using System.Text.Json;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace BeautySalon.Infrastructure.Email;

/// <summary>
/// Delivers outbox messages in the background. Safe with several app instances: each batch is claimed with
/// <c>FOR UPDATE SKIP LOCKED</c>. Failures are retried with exponential backoff, then parked (dead letter).
/// </summary>
public sealed partial class OutboxProcessor(
    IServiceScopeFactory scopes,
    IOptions<EmailOptions> options,
    TimeProvider clock,
    ILogger<OutboxProcessor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                while (await ProcessBatchAsync(stoppingToken) > 0)
                {
                    // keep going while there is work
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogBatchFailed(logger, ex);
            }

            try
            {
                await Task.Delay(options.Value.PollInterval, clock, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>Sends up to 10 due messages. Returns how many were processed.</summary>
    public async Task<int> ProcessBatchAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var transport = scope.ServiceProvider.GetRequiredService<IEmailTransport>();
        var attachments = scope.ServiceProvider.GetRequiredService<IAttachmentRenderer>();

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var now = clock.GetUtcNow();
            var batch = await db.OutboxMessages
                .FromSql($"""
                    SELECT * FROM outbox_messages
                    WHERE sent_at IS NULL AND failed_at IS NULL AND next_attempt_at <= {now}
                    ORDER BY created_at
                    LIMIT 10
                    FOR UPDATE SKIP LOCKED
                    """)
                .ToListAsync(ct);

            foreach (var message in batch)
            {
                message.Attempts++;
                try
                {
                    var email = JsonSerializer.Deserialize<EmailMessage>(message.Payload)
                        ?? throw new InvalidOperationException("Empty email payload.");
                    await transport.SendAsync(await BuildAsync(email, attachments, ct), ct);
                    message.SentAt = clock.GetUtcNow();
                    message.LastError = null;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    message.LastError = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message;
                    if (message.Attempts >= options.Value.MaxAttempts)
                    {
                        message.FailedAt = clock.GetUtcNow();
                        LogGaveUp(logger, message.Id, message.Attempts, ex);
                    }
                    else
                    {
                        message.NextAttemptAt = clock.GetUtcNow().AddMinutes(Math.Pow(2, message.Attempts));
                        LogWillRetry(logger, message.Id, message.Attempts, ex);
                    }
                }
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return batch.Count;
        });
    }

    private async Task<MimeMessage> BuildAsync(EmailMessage email, IAttachmentRenderer attachments, CancellationToken ct)
    {
        var o = options.Value;
        var mime = new MimeMessage { Subject = email.Subject };
        mime.From.Add(new MailboxAddress(o.FromName ?? o.FromAddress, o.FromAddress));
        mime.To.Add(new MailboxAddress(email.ToName ?? email.To, email.To));

        var body = new BodyBuilder { HtmlBody = email.Html, TextBody = email.Text };
        foreach (var a in email.Attachments ?? [])
        {
            var (bytes, contentType) = await attachments.RenderAsync(a, ct);
            body.Attachments.Add(a.FileName, bytes, ContentType.Parse(contentType));
        }

        mime.Body = body.ToMessageBody();
        return mime;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox batch failed")]
    private static partial void LogBatchFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox message {Id} failed (attempt {Attempt}); will retry")]
    private static partial void LogWillRetry(ILogger logger, Guid id, int attempt, Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox message {Id} failed after {Attempt} attempts; giving up")]
    private static partial void LogGaveUp(ILogger logger, Guid id, int attempt, Exception ex);
}
