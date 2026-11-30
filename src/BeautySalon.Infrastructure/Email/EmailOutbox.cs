using System.Text.Json;
using BeautySalon.Infrastructure.Persistence;

namespace BeautySalon.Infrastructure.Email;

/// <summary>Queues emails in the current unit of work. Call <c>SaveChanges</c> to commit them with the business change.</summary>
public interface IEmailOutbox
{
    void Enqueue(EmailMessage message);
}

internal sealed class EmailOutbox(AppDbContext db, TimeProvider clock) : IEmailOutbox
{
    public void Enqueue(EmailMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var now = clock.GetUtcNow();
        db.OutboxMessages.Add(new OutboxMessage
        {
            Type = OutboxMessageTypes.Email,
            Payload = JsonSerializer.Serialize(message),
            CreatedAt = now,
            NextAttemptAt = now,
        });
    }
}
