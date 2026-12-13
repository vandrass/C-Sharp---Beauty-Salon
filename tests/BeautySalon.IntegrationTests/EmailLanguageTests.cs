using System.Reflection;
using System.Text.RegularExpressions;
using BeautySalon.Domain.Settings;
using BeautySalon.Infrastructure.Email;

namespace BeautySalon.IntegrationTests;

/// <summary>Email wording per language (ADR 0013). Pure template tests: no database needed.</summary>
public partial class EmailLanguageTests
{
    private static readonly SalonProfile Salon = SalonProfile.Create(
        new SalonProfileDetails("Beauty Salon", "1 Main St", null, null, null, "ILS", true, null), TimeProvider.System);

    private static readonly BookingSummary Booking = new("Haircut", new DateTimeOffset(2026, 5, 5, 14, 0, 0, TimeSpan.FromHours(3)), "Dana", 120m, "ILS");

    [Fact]
    public void Without_a_preference_the_salon_language_is_used()
    {
        var message = EmailTemplates.AppointmentReminder("a@b.co", "Noa", Booking, "https://x/my", Salon);
        message.Subject.ShouldBe("Reminder: Haircut, Tuesday 5 May 2026, 14:00");
        message.Html.ShouldContain("dir=\"ltr\"");
    }

    [Fact]
    public void Hebrew_emails_are_right_to_left()
    {
        var message = EmailTemplates.AppointmentReminder("a@b.co", "Noa", Booking, "https://x/my", Salon, "he");
        message.Subject.ShouldStartWith("תזכורת: Haircut, ");
        message.Html.ShouldContain("lang=\"he\" dir=\"rtl\"");
        message.Html.ShouldContain("שלום Noa,");
        message.Text.ShouldContain("מחיר: 120.00 ILS");
    }

    [Fact]
    public void Russian_dates_use_the_genitive_month()
    {
        var message = EmailTemplates.BookingReceived("a@b.co", "Ольга", Booking, requested: false, "https://x/my", Salon, "ru");
        message.Subject.ShouldBe("Вы записаны: Haircut, вторник 5 мая 2026, 14:00");
        message.Html.ShouldContain("Здравствуйте, Ольга!");
    }

    [Fact]
    public void Staff_roles_are_translated_in_invitations()
    {
        var message = EmailTemplates.StaffInvitation("a@b.co", "Dana", "Receptionist", "Owner", "https://x/accept", Salon, "ru");
        message.Text.ShouldContain("с ролью «Администратор»");
    }

    [Fact]
    public void User_data_is_still_html_encoded()
    {
        var message = EmailTemplates.PasswordReset("a@b.co", "<script>", "https://x/reset", Salon, "he");
        message.Html.ShouldNotContain("<script>");
        message.Html.ShouldContain("&lt;script&gt;");
    }

    [Theory]
    [InlineData("Hebrew")]
    [InlineData("Russian")]
    public void Every_language_has_the_same_placeholders_as_English(string language)
    {
        var type = typeof(EmailTemplates).Assembly.GetType("BeautySalon.Infrastructure.Email.EmailText", throwOnError: true)!;
        var english = type.GetProperty("English", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
        var other = type.GetProperty(language, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.PropertyType == typeof(string)))
        {
            var en = (string)property.GetValue(english)!;
            var translated = (string)property.GetValue(other)!;
            translated.ShouldNotBeNullOrWhiteSpace(property.Name);
            Placeholders(translated).ShouldBe(Placeholders(en), $"{language}.{property.Name}");
        }
    }

    private static string[] Placeholders(string text) =>
        [.. PlaceholderPattern().Matches(text).Select(m => m.Value).Distinct().Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"\{\d\}")]
    private static partial Regex PlaceholderPattern();
}
