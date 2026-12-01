using System.Globalization;
using System.Net;
using BeautySalon.Domain.Billing;
using BeautySalon.Domain.Settings;

namespace BeautySalon.Infrastructure.Email;

/// <summary>Plain, mobile-friendly emails (HTML + text). All user data is HTML-encoded.</summary>
public static class EmailTemplates
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public static EmailMessage InvoiceReceipt(Invoice invoice, SalonProfile salon, string to)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(salon);
        var total = $"{invoice.Total.ToString("N2", Culture)} {invoice.Currency}";
        var subject = $"Your receipt {invoice.Number} from {salon.Name}";
        var html = Layout(salon, $"""
            <p>Hi {E(invoice.CustomerName)},</p>
            <p>Thank you for your visit. Your receipt <strong>{E(invoice.Number)}</strong> for <strong>{E(total)}</strong> is attached.</p>
            """);
        var text = $"Hi {invoice.CustomerName},\n\nThank you for your visit. Your receipt {invoice.Number} for {total} is attached.\n\n{salon.Name}";
        return new EmailMessage(to, invoice.CustomerName, subject, html, text,
            [new EmailAttachmentRef(AttachmentKinds.InvoicePdf, invoice.Id, $"receipt-{invoice.Number}.pdf")]);
    }

    public static EmailMessage PasswordReset(string to, string name, string link, SalonProfile salon)
    {
        ArgumentNullException.ThrowIfNull(salon);
        var html = Layout(salon, $"""
            <p>Hi {E(name)},</p>
            <p>Someone asked to reset the password for your {E(salon.Name)} account. If it was you, choose a new password:</p>
            {Button(link, "Choose a new password")}
            <p style="color:#666">The link works for 1 day. If you didn't ask for this, ignore this email; your password stays the same.</p>
            """);
        var text = $"Hi {name},\n\nReset your password: {link}\n\nThe link works for 1 day. If you didn't ask for this, ignore this email.";
        return new EmailMessage(to, name, $"Reset your {salon.Name} password", html, text);
    }

    public static EmailMessage StaffInvitation(string to, string name, string role, string invitedBy, string link, SalonProfile salon)
    {
        ArgumentNullException.ThrowIfNull(salon);
        var html = Layout(salon, $"""
            <p>Hi {E(name)},</p>
            <p>{E(invitedBy)} invited you to the {E(salon.Name)} back office as <strong>{E(role)}</strong>.</p>
            {Button(link, "Accept invitation")}
            <p style="color:#666">The link works for 3 days.</p>
            """);
        var text = $"Hi {name},\n\n{invitedBy} invited you to the {salon.Name} back office as {role}.\nAccept: {link}\n\nThe link works for 3 days.";
        return new EmailMessage(to, name, $"You're invited to {salon.Name}", html, text);
    }

    private static string Layout(SalonProfile salon, string content) => $"""
        <!doctype html>
        <html><body style="margin:0;padding:24px;background:#fdf7f8;font-family:Arial,Helvetica,sans-serif;color:#222">
          <div style="max-width:560px;margin:0 auto;background:#fff;border-radius:12px;padding:24px;border:1px solid #f1d9df">
            <h1 style="margin:0 0 16px;font-size:20px;color:#b0004a">{E(salon.Name)}</h1>
            {content}
          </div>
          <p style="max-width:560px;margin:12px auto 0;font-size:12px;color:#888;text-align:center">
            {E(string.Join(" · ", new[] { salon.Address, salon.Phone, salon.Email }.Where(x => x is not null)))}
          </p>
        </body></html>
        """;

    private static string Button(string link, string label) =>
        $"""<p><a href="{E(link)}" style="display:inline-block;background:#b0004a;color:#fff;padding:12px 20px;border-radius:999px;text-decoration:none">{E(label)}</a></p>""";

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
