using System.Net;
using BeautySalon.Domain.Billing;
using BeautySalon.Domain.Settings;

namespace BeautySalon.Infrastructure.Email;

/// <summary>
/// Plain, mobile-friendly emails (HTML + text). All user data is HTML-encoded. Each email is written in the
/// recipient's language when known, otherwise in the salon's language (ADR 0013); Hebrew emails are right to left.
/// </summary>
public static class EmailTemplates
{
    public static EmailMessage InvoiceReceipt(Invoice invoice, SalonProfile salon, string to, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(salon);
        var t = Text(language, salon);
        var total = EmailText.Money(invoice.Total, invoice.Currency);
        var html = Layout(salon, t, $"""
            <p>{E(t.F(t.Hi, invoice.CustomerName))}</p>
            <p>{E(t.F(t.ReceiptBody, invoice.Number, total))}</p>
            """);
        var text = $"{t.F(t.Hi, invoice.CustomerName)}\n\n{t.F(t.ReceiptBody, invoice.Number, total)}\n\n{salon.Name}";
        return new EmailMessage(to, invoice.CustomerName, t.F(t.ReceiptSubject, invoice.Number, salon.Name), html, text,
            [new EmailAttachmentRef(AttachmentKinds.InvoicePdf, invoice.Id, $"receipt-{invoice.Number}.pdf")]);
    }

    public static EmailMessage PasswordReset(string to, string name, string link, SalonProfile salon, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(salon);
        var t = Text(language, salon);
        var html = Layout(salon, t, $"""
            <p>{E(t.F(t.Hi, name))}</p>
            <p>{E(t.F(t.ResetBody, salon.Name))}</p>
            {Button(link, t.ResetButton)}
            <p style="color:#666">{E(t.ResetNote)}</p>
            """);
        var text = $"{t.F(t.Hi, name)}\n\n{t.F(t.ResetBody, salon.Name)}\n{link}\n\n{t.ResetNote}";
        return new EmailMessage(to, name, t.F(t.ResetSubject, salon.Name), html, text);
    }

    public static EmailMessage StaffInvitation(string to, string name, string role, string invitedBy, string link, SalonProfile salon, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(salon);
        var t = Text(language, salon);
        var body = t.F(t.InviteBody, invitedBy, salon.Name, t.Role(role));
        var html = Layout(salon, t, $"""
            <p>{E(t.F(t.Hi, name))}</p>
            <p>{E(body)}</p>
            {Button(link, t.InviteButton)}
            <p style="color:#666">{E(t.InviteNote)}</p>
            """);
        var text = $"{t.F(t.Hi, name)}\n\n{body}\n{t.InviteButton}: {link}\n\n{t.InviteNote}";
        return new EmailMessage(to, name, t.F(t.InviteSubject, salon.Name), html, text);
    }

    /// <summary>Client portal sign-up: confirms the address before the account can sign in.</summary>
    public static EmailMessage ConfirmEmail(string to, string name, string link, SalonProfile salon, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(salon);
        var t = Text(language, salon);
        var html = Layout(salon, t, $"""
            <p>{E(t.F(t.Hi, name))}</p>
            <p>{E(t.F(t.ConfirmBody, salon.Name))}</p>
            {Button(link, t.ConfirmButton)}
            <p style="color:#666">{E(t.ConfirmNote)}</p>
            """);
        var text = $"{t.F(t.Hi, name)}\n\n{t.F(t.ConfirmBody, salon.Name)}\n{link}\n\n{t.ConfirmNote}";
        return new EmailMessage(to, name, t.F(t.ConfirmSubject, salon.Name), html, text);
    }

    /// <summary>Sent instead of a confirmation when someone signs up with an address that already has an account (no enumeration).</summary>
    public static EmailMessage AccountAlreadyExists(string to, string name, string signInLink, string resetLink, SalonProfile salon, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(salon);
        var t = Text(language, salon);
        var html = Layout(salon, t, $"""
            <p>{E(t.F(t.Hi, name))}</p>
            <p>{E(t.F(t.ExistsBody, salon.Name))}</p>
            {Button(signInLink, t.SignIn)}
            <p style="color:#666">{E(t.ForgotPassword)} <a href="{E(resetLink)}">{E(t.ResetItHere)}</a>. {E(t.ExistsNote)}</p>
            """);
        var text = $"{t.F(t.Hi, name)}\n\n{t.F(t.ExistsBody, salon.Name)}\n{t.SignIn}: {signInLink}\n{t.ForgotPassword} {resetLink}";
        return new EmailMessage(to, name, t.F(t.ExistsSubject, salon.Name), html, text);
    }

    /// <summary>Online booking received: confirmed at once, or waiting for the salon's approval.</summary>
    public static EmailMessage BookingReceived(string to, string name, BookingSummary booking, bool requested, string manageLink, SalonProfile salon, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(salon);
        var t = Text(language, salon);
        var intro = requested ? t.RequestedIntro : t.BookedIntro;
        var html = Layout(salon, t, $"""
            <p>{E(t.F(t.Hi, name))}</p>
            <p>{E(intro)}</p>
            {Details(booking, t)}
            {Button(manageLink, t.MyAppointments)}
            """);
        var text = $"{t.F(t.Hi, name)}\n\n{intro}\n\n{DetailsText(booking, t)}\n\n{t.ManageAppointments}: {manageLink}";
        var subject = requested ? t.F(t.RequestedSubject, booking.ServiceName) : t.F(t.BookedSubject, booking.ServiceName, t.Date(booking.LocalStart));
        return new EmailMessage(to, name, subject, html, text);
    }

    /// <summary>The salon confirmed or declined an online request.</summary>
    public static EmailMessage BookingDecision(string to, string name, BookingSummary booking, bool confirmed, string? reason, string manageLink, SalonProfile salon, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(salon);
        var t = Text(language, salon);
        var intro = confirmed ? t.ConfirmedIntro
            : string.IsNullOrWhiteSpace(reason) ? t.DeclinedIntro
            : t.F(t.DeclinedReasonIntro, reason.Trim());
        var html = Layout(salon, t, $"""
            <p>{E(t.F(t.Hi, name))}</p>
            <p>{E(intro)}</p>
            {Details(booking, t)}
            {Button(manageLink, confirmed ? t.MyAppointments : t.BookAnotherTime)}
            """);
        var text = $"{t.F(t.Hi, name)}\n\n{intro}\n\n{DetailsText(booking, t)}\n\n{manageLink}";
        var subject = confirmed ? t.F(t.ConfirmedSubject, booking.ServiceName, t.Date(booking.LocalStart)) : t.F(t.DeclinedSubject, booking.ServiceName);
        return new EmailMessage(to, name, subject, html, text);
    }

    /// <summary>"See you tomorrow" (backlog E8-7). Includes how to cancel, so a no-show becomes a free slot.</summary>
    public static EmailMessage AppointmentReminder(string to, string name, BookingSummary booking, string manageLink, SalonProfile salon, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(salon);
        var t = Text(language, salon);
        var html = Layout(salon, t, $"""
            <p>{E(t.F(t.Hi, name))}</p>
            <p>{E(t.ReminderIntro)}</p>
            {Details(booking, t)}
            <p>{E(t.ReminderCancel)}</p>
            {Button(manageLink, t.MyAppointments)}
            """);
        var text = $"{t.F(t.Hi, name)}\n\n{t.ReminderIntro}\n\n{DetailsText(booking, t)}\n\n{t.ReminderCancel} {manageLink}";
        return new EmailMessage(to, name, t.F(t.ReminderSubject, booking.ServiceName, t.Date(booking.LocalStart)), html, text);
    }

    private static EmailText Text(string? language, SalonProfile salon) => EmailText.For(language ?? salon.Language);

    private static string Details(BookingSummary b, EmailText t) => $"""
        <table style="border-collapse:collapse;margin:12px 0">
          <tr><td style="padding:{t.LabelPadding};color:#666">{E(t.Service)}</td><td><strong>{E(b.ServiceName)}</strong></td></tr>
          <tr><td style="padding:{t.LabelPadding};color:#666">{E(t.When)}</td><td>{E(t.Date(b.LocalStart))}</td></tr>
          <tr><td style="padding:{t.LabelPadding};color:#666">{E(t.With)}</td><td>{E(b.StaffName)}</td></tr>
          <tr><td style="padding:{t.LabelPadding};color:#666">{E(t.Price)}</td><td><bdi dir="ltr">{E(EmailText.Money(b.Price, b.Currency))}</bdi></td></tr>
        </table>
        """;

    private static string DetailsText(BookingSummary b, EmailText t) =>
        $"{t.Service}: {b.ServiceName}\n{t.When}: {t.Date(b.LocalStart)}\n{t.With}: {b.StaffName}\n{t.Price}: {EmailText.Money(b.Price, b.Currency)}";

    private static string Layout(SalonProfile salon, EmailText t, string content) => $"""
        <!doctype html>
        <html lang="{t.Culture.TwoLetterISOLanguageName}" dir="{(t.RightToLeft ? "rtl" : "ltr")}">
        <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"></head>
        <body style="margin:0;padding:24px;background:#fdf7f8;font-family:Arial,Helvetica,sans-serif;color:#222">
          <div dir="{(t.RightToLeft ? "rtl" : "ltr")}" style="max-width:560px;margin:0 auto;background:#fff;border-radius:12px;padding:24px;border:1px solid #f1d9df;text-align:{(t.RightToLeft ? "right" : "left")}">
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

/// <summary>What an appointment email shows, already in salon-local time; the template formats it in the email's language.</summary>
public sealed record BookingSummary(string ServiceName, DateTimeOffset LocalStart, string StaffName, decimal Price, string Currency);
