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

    /// <summary>Client portal sign-up: confirms the address before the account can sign in.</summary>
    public static EmailMessage ConfirmEmail(string to, string name, string link, SalonProfile salon)
    {
        ArgumentNullException.ThrowIfNull(salon);
        var html = Layout(salon, $"""
            <p>Hi {E(name)},</p>
            <p>Welcome to {E(salon.Name)}! Confirm your email address to finish creating your account and book online:</p>
            {Button(link, "Confirm my email")}
            <p style="color:#666">The link works for 3 days. If you didn't sign up, ignore this email.</p>
            """);
        var text = $"Hi {name},\n\nConfirm your email to finish signing up at {salon.Name}: {link}\n\nThe link works for 3 days. If you didn't sign up, ignore this email.";
        return new EmailMessage(to, name, $"Confirm your email for {salon.Name}", html, text);
    }

    /// <summary>Sent instead of a confirmation when someone signs up with an address that already has an account (no enumeration).</summary>
    public static EmailMessage AccountAlreadyExists(string to, string name, string signInLink, string resetLink, SalonProfile salon)
    {
        ArgumentNullException.ThrowIfNull(salon);
        var html = Layout(salon, $"""
            <p>Hi {E(name)},</p>
            <p>Someone tried to create a {E(salon.Name)} account with this email address, but you already have one.</p>
            {Button(signInLink, "Sign in")}
            <p style="color:#666">Forgot your password? <a href="{E(resetLink)}">Reset it here</a>. If this wasn't you, ignore this email.</p>
            """);
        var text = $"Hi {name},\n\nYou already have a {salon.Name} account. Sign in: {signInLink}\nForgot your password? {resetLink}";
        return new EmailMessage(to, name, $"You already have a {salon.Name} account", html, text);
    }

    /// <summary>Online booking received: confirmed at once, or waiting for the salon's approval.</summary>
    public static EmailMessage BookingReceived(string to, string name, BookingSummary booking, bool requested, string manageLink, SalonProfile salon)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(salon);
        var intro = requested
            ? "We received your booking request. We'll email you as soon as the salon confirms it."
            : "Your appointment is booked. See you soon!";
        var html = Layout(salon, $"""
            <p>Hi {E(name)},</p>
            <p>{E(intro)}</p>
            {Details(booking)}
            {Button(manageLink, "My appointments")}
            """);
        var text = $"Hi {name},\n\n{intro}\n\n{booking.Text}\n\nManage your appointments: {manageLink}";
        return new EmailMessage(to, name, requested ? $"Booking request: {booking.ServiceName}" : $"Booked: {booking.ServiceName}, {booking.When}", html, text);
    }

    /// <summary>The salon confirmed or declined an online request.</summary>
    public static EmailMessage BookingDecision(string to, string name, BookingSummary booking, bool confirmed, string? reason, string manageLink, SalonProfile salon)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(salon);
        var intro = confirmed
            ? "Good news: the salon confirmed your appointment."
            : $"Sorry, the salon couldn't accept your booking request{(string.IsNullOrWhiteSpace(reason) ? "." : $": {reason}")} Please choose another time.";
        var html = Layout(salon, $"""
            <p>Hi {E(name)},</p>
            <p>{E(intro)}</p>
            {Details(booking)}
            {Button(manageLink, confirmed ? "My appointments" : "Book another time")}
            """);
        var text = $"Hi {name},\n\n{intro}\n\n{booking.Text}\n\n{manageLink}";
        return new EmailMessage(to, name, confirmed ? $"Confirmed: {booking.ServiceName}, {booking.When}" : $"Not confirmed: {booking.ServiceName}", html, text);
    }

    /// <summary>"See you tomorrow" (backlog E8-7). Includes how to cancel, so a no-show becomes a free slot.</summary>
    public static EmailMessage AppointmentReminder(string to, string name, BookingSummary booking, string manageLink, SalonProfile salon)
    {
        ArgumentNullException.ThrowIfNull(booking);
        ArgumentNullException.ThrowIfNull(salon);
        var html = Layout(salon, $"""
            <p>Hi {E(name)},</p>
            <p>A reminder of your appointment tomorrow:</p>
            {Details(booking)}
            <p>Can't make it? Please let us know so someone else can have the time.</p>
            {Button(manageLink, "My appointments")}
            """);
        var text = $"Hi {name},\n\nA reminder of your appointment tomorrow:\n\n{booking.Text}\n\nCan't make it? Please let us know: {manageLink}";
        return new EmailMessage(to, name, $"Reminder: {booking.ServiceName}, {booking.When}", html, text);
    }

    private static string Details(BookingSummary b) => $"""
        <table style="border-collapse:collapse;margin:12px 0">
          <tr><td style="padding:4px 12px 4px 0;color:#666">Service</td><td><strong>{E(b.ServiceName)}</strong></td></tr>
          <tr><td style="padding:4px 12px 4px 0;color:#666">When</td><td>{E(b.When)}</td></tr>
          <tr><td style="padding:4px 12px 4px 0;color:#666">With</td><td>{E(b.StaffName)}</td></tr>
          <tr><td style="padding:4px 12px 4px 0;color:#666">Price</td><td>{E(b.PriceText)}</td></tr>
        </table>
        """;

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

/// <summary>What an appointment email shows, already formatted in salon-local time.</summary>
public sealed record BookingSummary(string ServiceName, DateTimeOffset LocalStart, string StaffName, decimal Price, string Currency)
{
    public string When => LocalStart.ToString("dddd d MMMM yyyy, HH:mm", CultureInfo.InvariantCulture);

    public string PriceText => $"{Price.ToString("N2", CultureInfo.InvariantCulture)} {Currency}";

    public string Text => $"{ServiceName}\n{When}\nWith {StaffName}\n{PriceText}";
}
