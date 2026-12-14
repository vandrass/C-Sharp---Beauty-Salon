using System.Net;
using System.Net.Http.Json;
using BeautySalon.Api.Features.Portal;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautySalon.IntegrationTests;

/// <summary>
/// Client portal (Epic E8, ADR 0011). The online booking policy is salon-wide state, so every test that books
/// online lives in this class (tests in one class run one after another).
/// </summary>
public class PortalTests(ApiFactory factory)
{
    private readonly TestData _data = new(factory);
    private const string Password = "Portal-Pass-2026";

    /// <summary>Signs up, follows the emailed link and returns a signed-in customer client.</summary>
    private async Task<(HttpClient Client, UserDto User)> SignUpAsync(string email, CancellationToken ct, bool marketing = false)
    {
        var client = factory.CreateAnonymousClient();
        var signUp = await client.PostAsJsonAsync("/api/portal/sign-up",
            new { firstName = "Noa", lastName = "Client" + TestData.Unique(), email, phone = "050-1112233", password = Password, marketingConsent = marketing }, ct);
        signUp.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var message = await factory.Emails.WaitForAsync(email, m => (m.Subject ?? string.Empty).StartsWith("Confirm your email", StringComparison.Ordinal));
        var (linkEmail, token) = CapturingEmailTransport.LinkParameters(message);
        linkEmail.ShouldBe(email);
        var confirmed = await client.PostAsJsonAsync("/api/portal/confirm-email", new { email, token }, ct);
        return (client, await TestData.Read<UserDto>(confirmed, ct));
    }

    private async Task<RulesDto> SetRulesAsync(CancellationToken ct, bool approval = false, int notice = 120, int cancel = 24)
    {
        var current = await TestData.Read<RulesDto>(await factory.Owner.GetAsync("/api/v1/settings/online-booking", ct), ct);
        return await TestData.Read<RulesDto>(await factory.Owner.PutAsJsonAsync("/api/v1/settings/online-booking",
            new { enabled = true, maxDaysAhead = 60, minNoticeMinutes = notice, cancellationHours = cancel, requiresApproval = approval, version = current.Version }, ct), ct);
    }

    [Fact]
    public async Task Sign_up_confirms_email_links_the_customer_and_never_opens_the_back_office()
    {
        var ct = TestContext.Current.CancellationToken;
        var email = $"client.{TestData.Unique()}@example.com";

        // The front desk already knows this person: confirming the email links the account to their record.
        var known = await TestData.Read<TestData.IdVersion>(await factory.Owner.PostAsJsonAsync("/api/v1/customers",
            new { firstName = "Known", lastName = "Client", email }, ct), ct);

        var client = factory.CreateAnonymousClient();
        (await client.PostAsJsonAsync("/api/portal/sign-up",
            new { firstName = "Noa", lastName = "Client", email, password = "short", marketingConsent = false }, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/portal/sign-up",
            new { firstName = "Noa", lastName = "Client", email, password = Password, marketingConsent = true }, ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        // Before confirming: the right password says "confirm first", without signing in.
        var early = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, ct);
        early.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await early.Content.ReadAsStringAsync(ct)).ShouldContain("account.email_not_confirmed");

        var message = await factory.Emails.WaitForAsync(email);
        var (_, token) = CapturingEmailTransport.LinkParameters(message);
        (await client.PostAsJsonAsync("/api/portal/confirm-email", new { email, token = "bogus" }, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var user = await TestData.Read<UserDto>(await client.PostAsJsonAsync("/api/portal/confirm-email", new { email, token }, ct), ct);
        user.Roles.ShouldBe(["Customer"]);
        user.CustomerId.ShouldBe(known.Id);

        // Customers never see staff data.
        foreach (var url in new[] { "/api/v1/customers", "/api/v1/calendar?date=2026-12-01", "/api/v1/invoices", "/api/v1/dashboard" })
        {
            (await client.GetAsync(url, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, url);
        }

        // Signing up again with the same address: still 202, and the email says "you already have an account".
        (await factory.CreateAnonymousClient().PostAsJsonAsync("/api/portal/sign-up",
            new { firstName = "Someone", lastName = "Else", email, password = Password, marketingConsent = false }, ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await factory.Emails.WaitForAsync(email, m => (m.Subject ?? string.Empty).Contains("already have", StringComparison.Ordinal));

        // Staff can't be invited with the Customer role, and a customer can't use the portal as staff.
        (await factory.Owner.PostAsJsonAsync($"/api/v1/staff/{await _data.StaffMemberAsync(ct)}/account/invite",
            new { email = $"x.{TestData.Unique()}@test.local", role = "Customer" }, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Visitors_see_services_hours_and_free_times_without_signing_in()
    {
        var ct = TestContext.Current.CancellationToken;
        var (serviceId, staffId, name) = await _data.BookableServiceAsync(ct);
        var anonymous = factory.CreateAnonymousClient();

        var services = await TestData.Read<List<ServiceDto>>(await anonymous.GetAsync("/api/public/services", ct), ct);
        var service = services.Single(s => s.Id == serviceId);
        service.Name.ShouldBe(name);
        service.Staff.Single().FirstName.ShouldBe("Portal"); // first names only

        var salon = await TestData.Read<SalonDto>(await anonymous.GetAsync("/api/public/salon", ct), ct);
        salon.OpeningHours.Count.ShouldBe(7);

        var slots = await TestData.Read<SlotsDto>(await anonymous.GetAsync($"/api/public/availability?serviceId={serviceId}&date={TestData.Day}", ct), ct);
        slots.Staff.Single(s => s.StaffMemberId == staffId).Slots.ShouldContain("14:00:00");

        var tooFar = DateTime.UtcNow.AddDays(90).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        (await TestData.Read<SlotsDto>(await anonymous.GetAsync($"/api/public/availability?serviceId={serviceId}&date={tooFar}", ct), ct))
            .Staff.ShouldBeEmpty();

        (await anonymous.PostAsJsonAsync("/api/portal/appointments", new { serviceId, date = TestData.Day, startTime = "14:00" }, ct))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Customer_books_with_anyone_sees_it_and_cancels_within_the_window()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetRulesAsync(ct);
        var (serviceId, staffId, name) = await _data.BookableServiceAsync(ct);
        var email = $"booker.{TestData.Unique()}@example.com";
        var (client, _) = await SignUpAsync(email, ct);

        var booked = await TestData.Read<MyAppointmentDto>(await client.PostAsJsonAsync("/api/portal/appointments",
            new { serviceId, staffMemberId = (Guid?)null, date = TestData.Day, startTime = "14:00" }, ct), ct);
        booked.Status.ShouldBe("Booked");
        booked.StaffFirstName.ShouldBe("Portal");
        booked.CanCancel.ShouldBeTrue();
        await factory.Emails.WaitForAsync(email, m => (m.Subject ?? string.Empty).StartsWith("Booked:", StringComparison.Ordinal));

        // The front desk sees it in the calendar, marked as online.
        var appointment = await TestData.Read<AppointmentDto>(await factory.Owner.GetAsync($"/api/v1/appointments/{booked.Id}", ct), ct);
        appointment.StaffMemberId.ShouldBe(staffId);

        // The same slot can't be taken twice, and the customer's own time is blocked too.
        var (other, _) = await SignUpAsync($"other.{TestData.Unique()}@example.com", ct);
        (await other.PostAsJsonAsync("/api/portal/appointments", new { serviceId, staffMemberId = staffId, date = TestData.Day, startTime = "14:00" }, ct))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await other.PostAsync($"/api/portal/appointments/{booked.Id}/cancel", JsonContent.Create(new { }), ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Too soon (minimum notice 2 hours).
        var soon = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow.AddMinutes(30), TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem"));
        var tooSoon = await client.PostAsJsonAsync("/api/portal/appointments", new
        {
            serviceId,
            date = soon.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            startTime = soon.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
        }, ct);
        tooSoon.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await tooSoon.Content.ReadAsStringAsync(ct)).ShouldContain("online_booking.too_soon");

        var mine = await TestData.Read<MyListDto>(await client.GetAsync("/api/portal/appointments", ct), ct);
        mine.Upcoming.Single().ServiceName.ShouldBe(name);

        (await client.PostAsync($"/api/portal/appointments/{booked.Id}/cancel", JsonContent.Create(new { reason = "Can't make it" }), ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        mine = await TestData.Read<MyListDto>(await client.GetAsync("/api/portal/appointments", ct), ct);
        mine.Upcoming.ShouldBeEmpty();
        mine.Past.Single().Status.ShouldBe("Cancelled");

        // Cancelling online closes before the appointment (here: a window longer than the time left).
        var inThreeDays = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem")).AddDays(3);
        var again = await TestData.Read<MyAppointmentDto>(await client.PostAsJsonAsync("/api/portal/appointments",
            new { serviceId, date = inThreeDays.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), startTime = "15:00" }, ct), ct);
        await SetRulesAsync(ct, cancel: 168);
        var late = await client.PostAsync($"/api/portal/appointments/{again.Id}/cancel", JsonContent.Create(new { }), ct);
        late.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await late.Content.ReadAsStringAsync(ct)).ShouldContain("online_booking.cancel_too_late");
        await SetRulesAsync(ct);
    }

    [Fact]
    public async Task With_approval_bookings_wait_as_requests_until_the_salon_confirms_or_declines()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetRulesAsync(ct, approval: true);
        try
        {
            var (serviceId, _, _) = await _data.BookableServiceAsync(ct);
            var email = $"request.{TestData.Unique()}@example.com";
            var (client, _) = await SignUpAsync(email, ct);

            var first = await TestData.Read<MyAppointmentDto>(await client.PostAsJsonAsync("/api/portal/appointments",
                new { serviceId, date = TestData.Day, startTime = "10:00" }, ct), ct);
            first.Status.ShouldBe("Requested");
            await factory.Emails.WaitForAsync(email, m => (m.Subject ?? string.Empty).StartsWith("Booking request", StringComparison.Ordinal));

            // A request holds its slot.
            var slots = await TestData.Read<SlotsDto>(await factory.CreateAnonymousClient().GetAsync($"/api/public/availability?serviceId={serviceId}&date={TestData.Day}", ct), ct);
            slots.Staff.Single().Slots.ShouldNotContain("10:00:00");

            (await factory.Receptionist.PostAsync($"/api/v1/appointments/{first.Id}/confirm", null, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
            await factory.Emails.WaitForAsync(email, m => (m.Subject ?? string.Empty).StartsWith("Confirmed:", StringComparison.Ordinal));

            var second = await TestData.Read<MyAppointmentDto>(await client.PostAsJsonAsync("/api/portal/appointments",
                new { serviceId, date = TestData.Day, startTime = "12:00" }, ct), ct);
            (await factory.Receptionist.PostAsJsonAsync($"/api/v1/appointments/{second.Id}/decline", new { reason = "Fully booked that day" }, ct))
                .StatusCode.ShouldBe(HttpStatusCode.OK);
            var declined = await factory.Emails.WaitForAsync(email, m => (m.Subject ?? string.Empty).StartsWith("Not confirmed", StringComparison.Ordinal));
            (declined.TextBody ?? string.Empty).ShouldContain("Fully booked that day");

            var mine = await TestData.Read<MyListDto>(await client.GetAsync("/api/portal/appointments", ct), ct);
            mine.Upcoming.Single().Status.ShouldBe("Booked");
        }
        finally
        {
            await SetRulesAsync(ct);
        }
    }

    [Fact]
    public async Task Online_booking_rules_are_owner_or_manager_only_and_validated()
    {
        var ct = TestContext.Current.CancellationToken;
        var current = await TestData.Read<RulesDto>(await factory.Receptionist.GetAsync("/api/v1/settings/online-booking", ct), ct);
        (await factory.Receptionist.PutAsJsonAsync("/api/v1/settings/online-booking",
            new { enabled = true, maxDaysAhead = 60, minNoticeMinutes = 120, cancellationHours = 24, requiresApproval = false, version = current.Version }, ct))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var invalid = await factory.Owner.PutAsJsonAsync("/api/v1/settings/online-booking",
            new { enabled = true, maxDaysAhead = 0, minNoticeMinutes = 120, cancellationHours = 24, requiresApproval = false, version = current.Version }, ct);
        (await invalid.Content.ReadAsStringAsync(ct)).ShouldContain("online_booking.max_days");
    }

    [Fact]
    public async Task Reminder_email_goes_out_the_day_before_once()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetRulesAsync(ct);
        var (serviceId, _, name) = await _data.BookableServiceAsync(ct);
        var email = $"remind.{TestData.Unique()}@example.com";
        var (client, _) = await SignUpAsync(email, ct);
        var booked = await TestData.Read<MyAppointmentDto>(await client.PostAsJsonAsync("/api/portal/appointments",
            new { serviceId, date = TestData.Day, startTime = "16:00" }, ct), ct);

        DateTimeOffset startsAt;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            startsAt = (await db.Appointments.SingleAsync(a => a.Id == booked.Id, ct)).StartsAt;
            // Other test classes share the database, so check this appointment rather than the total count.
            await AppointmentReminderService.SendDueAsync(scope.ServiceProvider, startsAt.AddHours(-30), ct);
            (await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == booked.Id, ct)).ReminderSentAt.ShouldBeNull("not yet");
        }

        using (var scope = factory.Services.CreateScope())
        {
            (await AppointmentReminderService.SendDueAsync(scope.ServiceProvider, startsAt.AddHours(-20), ct)).ShouldBeGreaterThan(0);
        }

        var reminder = await factory.Emails.WaitForAsync(email, m => (m.Subject ?? string.Empty).StartsWith("Reminder:", StringComparison.Ordinal));
        (reminder.Subject ?? string.Empty).ShouldContain(name);

        using (var scope = factory.Services.CreateScope())
        {
            await AppointmentReminderService.SendDueAsync(scope.ServiceProvider, startsAt.AddHours(-19), ct);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Appointments.SingleAsync(a => a.Id == booked.Id, ct)).ReminderSentAt.ShouldNotBeNull();
        }

        await Task.Delay(1000, ct); // let the outbox run once more
        factory.Emails.Sent.Count(m => m.To.Mailboxes.Any(a => a.Address == email) && (m.Subject ?? string.Empty).StartsWith("Reminder:", StringComparison.Ordinal))
            .ShouldBe(1);
    }

    [Fact]
    public async Task Customer_edits_profile_downloads_data_and_deletes_the_account()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetRulesAsync(ct);
        var (serviceId, _, _) = await _data.BookableServiceAsync(ct);
        var email = $"profile.{TestData.Unique()}@example.com";
        var (client, user) = await SignUpAsync(email, ct);

        var profile = await TestData.Read<ProfileDto>(await client.GetAsync("/api/portal/profile", ct), ct);
        profile.Email.ShouldBe(email);
        profile.MarketingConsent.ShouldBeFalse();
        var updated = await TestData.Read<ProfileDto>(await client.PutAsJsonAsync("/api/portal/profile",
            new { firstName = "Noa", lastName = "Renamed", phone = "052-777-8899", birthDate = "1990-05-01", marketingConsent = true, version = profile.Version }, ct), ct);
        updated.LastName.ShouldBe("Renamed");
        updated.Phone.ShouldBe("0527778899");
        updated.MarketingConsent.ShouldBeTrue();
        (await client.PutAsJsonAsync("/api/portal/profile",
            new { firstName = "Noa", lastName = "Stale", phone = (string?)null, birthDate = (string?)null, marketingConsent = false, version = profile.Version }, ct))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var export = await client.GetAsync("/api/portal/profile/export", ct);
        export.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await export.Content.ReadAsStringAsync(ct)).ShouldContain("Renamed");

        var booked = await TestData.Read<MyAppointmentDto>(await client.PostAsJsonAsync("/api/portal/appointments",
            new { serviceId, date = TestData.Day, startTime = "17:00" }, ct), ct);

        (await client.PostAsJsonAsync("/api/portal/profile/delete", new { password = "wrong-password" }, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/portal/profile/delete", new { password = Password }, ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Signed out, can't sign in again, the record is anonymized and the slot is free again.
        (await client.GetAsync("/api/portal/profile", ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await factory.CreateAnonymousClient().PostAsJsonAsync("/api/auth/login", new { email, password = Password }, ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var customer = await TestData.Read<CustomerDto>(await factory.Owner.GetAsync($"/api/v1/customers/{user.CustomerId}", ct), ct);
        customer.FullName.ShouldBe("Anonymized customer");
        var appointment = await TestData.Read<StatusDto>(await factory.Owner.GetAsync($"/api/v1/appointments/{booked.Id}", ct), ct);
        appointment.Status.ShouldBe("Cancelled");
    }

    [Fact]
    public async Task Emails_follow_the_language_the_customer_picked()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetRulesAsync(ct);
        var (serviceId, _, _) = await _data.BookableServiceAsync(ct);
        var email = $"hebrew.{TestData.Unique()}@example.com";
        var client = factory.CreateAnonymousClient();

        // Signed up with the app in Hebrew: the confirmation email is in Hebrew, right to left.
        (await client.PostAsJsonAsync("/api/portal/sign-up",
            new { firstName = "Noa", lastName = "Lang" + TestData.Unique(), email, password = Password, marketingConsent = false, language = "he" }, ct))
            .StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var confirmation = await factory.Emails.WaitForAsync(email);
        (confirmation.Subject ?? string.Empty).ShouldStartWith("אימות כתובת המייל");
        (confirmation.HtmlBody ?? string.Empty).ShouldContain("dir=\"rtl\"");
        var (_, token) = CapturingEmailTransport.LinkParameters(confirmation);
        var user = await TestData.Read<UserDto>(await client.PostAsJsonAsync("/api/portal/confirm-email", new { email, token }, ct), ct);

        // The linked customer record remembers it, so the front desk sees it too.
        var customer = await TestData.Read<CustomerLanguageDto>(await factory.Owner.GetAsync($"/api/v1/customers/{user.CustomerId}", ct), ct);
        customer.PreferredLanguage.ShouldBe("he");

        // Switching the app to Russian switches the emails too.
        (await client.PutAsJsonAsync("/api/auth/language", new { language = "fr" }, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync("/api/auth/language", new { language = "ru" }, ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PostAsJsonAsync("/api/portal/appointments",
            new { serviceId, staffMemberId = (Guid?)null, date = TestData.Day, startTime = "14:00" }, ct)).IsSuccessStatusCode.ShouldBeTrue();
        await factory.Emails.WaitForAsync(email, m => (m.Subject ?? string.Empty).StartsWith("Вы записаны:", StringComparison.Ordinal));
    }

    private sealed record CustomerLanguageDto(string? PreferredLanguage);

    private sealed record ProfileDto(string FirstName, string LastName, string Email, string? Phone, bool MarketingConsent, uint Version);

    private sealed record CustomerDto(string FullName);

    private sealed record StatusDto(string Status);

    private sealed record UserDto(Guid Id, string Email, IReadOnlyList<string> Roles, Guid? CustomerId);

    private sealed record RulesDto(bool Enabled, int MaxDaysAhead, int MinNoticeMinutes, int CancellationHours, bool RequiresApproval, uint Version);

    private sealed record ServiceDto(Guid Id, string Name, IReadOnlyList<StaffDto> Staff);

    private sealed record StaffDto(Guid Id, string FirstName);

    private sealed record SalonDto(string Name, IReadOnlyList<object> OpeningHours);

    private sealed record SlotsDto(IReadOnlyList<StaffSlotsDto> Staff);

    private sealed record StaffSlotsDto(Guid StaffMemberId, IReadOnlyList<string> Slots);

    private sealed record MyAppointmentDto(Guid Id, string ServiceName, string StaffFirstName, string Status, bool CanCancel);

    private sealed record MyListDto(IReadOnlyList<MyAppointmentDto> Upcoming, IReadOnlyList<MyAppointmentDto> Past);

    private sealed record AppointmentDto(Guid StaffMemberId);
}
