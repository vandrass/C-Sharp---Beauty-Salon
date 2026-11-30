using BeautySalon.Domain.Scheduling;
using BeautySalon.Infrastructure.Documents;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Infrastructure.Email;

public interface IAttachmentRenderer
{
    Task<(byte[] Bytes, string ContentType)> RenderAsync(EmailAttachmentRef attachment, CancellationToken ct);
}

internal sealed class AttachmentRenderer(AppDbContext db, SalonTimeZone zone) : IAttachmentRenderer
{
    public async Task<(byte[] Bytes, string ContentType)> RenderAsync(EmailAttachmentRef attachment, CancellationToken ct)
    {
        switch (attachment.Kind)
        {
            case AttachmentKinds.InvoicePdf:
                var invoice = await db.Invoices.AsNoTracking().FirstAsync(i => i.Id == attachment.Id, ct);
                var salon = await db.SalonProfiles.AsNoTracking().FirstAsync(ct);
                return (InvoicePdf.Render(invoice, salon, zone.ToLocal), "application/pdf");
            default:
                throw new InvalidOperationException($"Unknown attachment kind '{attachment.Kind}'.");
        }
    }
}
