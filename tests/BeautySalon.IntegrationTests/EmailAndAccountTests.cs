using System.Net;
using System.Net.Http.Json;
using BeautySalon.Domain.Identity;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautySalon.IntegrationTests;

public class EmailAndAccountTests(ApiFactory factory)
{
    private readonly TestData _data = new(factory);

    [Fact]
    public async Task Receipt_is_emailed_with_the_pdf_attached()
    {
        var ct = TestContext.Current.CancellationToken;
        var email = $"receipt.{TestData.Unique()}@example.com";
        var (invoiceId, number) = await _data.IssuedInvoiceAsync(email, ct);

        var response = await factory.Receptionist.PostAsJsonAsync($"/api/v1/invoices/{invoiceId}/email", new { }, ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var message = await factory.Emails.WaitForAsync(email);
        (message.Subject ?? string.Empty).ShouldContain(number);
        var attachment = message.Attachments.OfType<MimeKit.MimePart>().ShouldHaveSingleItem();
        attachment.FileName.ShouldBe($"receipt-{number}.pdf");
        attachment.ContentType.MimeType.ShouldBe("application/pdf");
    }

    [Fact]
    public async Task Failed_sends_are_retried_later_with_the_error_recorded()
    {
        var ct = TestContext.Current.CancellationToken;
        var (invoiceId, _) = await _data.IssuedInvoiceAsync($"ok.{TestData.Unique()}@example.com", ct);
        var failing = $"fail.{TestData.Unique()}@example.com";

        (await factory.Owner.PostAsJsonAsync($"/api/v1/invoices/{invoiceId}/email", new { to = failing }, ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        Infrastructure.Email.OutboxMessage? row = null;
        for (var i = 0; i < 50 && row?.Attempts is not > 0; i++)
        {
            await Task.Delay(100, ct);
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            row = (await db.OutboxMessages.AsNoTracking().Where(m => m.LastError != null).ToListAsync(ct))
                .SingleOrDefault(m => m.Payload.Contains(failing, StringComparison.Ordinal));
        }

        row.ShouldNotBeNull();
        row.Attempts.ShouldBe(1);
        row.SentAt.ShouldBeNull();
        row.LastError.ShouldBe("Simulated SMTP failure");
        row.NextAttemptAt.ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddSeconds(30)); // backoff
    }

    [Fact]
    public async Task Forgotten_password_can_be_reset_with_the_emailed_link_once()
    {
        var ct = TestContext.Current.CancellationToken;
        var email = $"forgetful.{TestData.Unique()}@test.local";
        await factory.CreateUserAsync(email, Roles.Receptionist);
        var anonymous = factory.CreateAnonymousClient();

        (await anonymous.PostAsJsonAsync("/api/auth/forgot-password", new { email }, ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var message = await factory.Emails.WaitForAsync(email);
        var (linkEmail, token) = CapturingEmailTransport.LinkParameters(message);
        linkEmail.ShouldBe(email);

        var reset = await anonymous.PostAsJsonAsync("/api/auth/reset-password", new { email, token, newPassword = "Fresh-Password-42" }, ct);
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await factory.LoginAsync(email, "Fresh-Password-42")).ShouldNotBeNull();

        var reuse = await anonymous.PostAsJsonAsync("/api/auth/reset-password", new { email, token, newPassword = "Another-Password-42" }, ct);
        reuse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Unknown_email_gets_the_same_answer_and_no_email()
    {
        var ct = TestContext.Current.CancellationToken;
        var email = $"nobody.{TestData.Unique()}@test.local";

        var response = await factory.CreateAnonymousClient().PostAsJsonAsync("/api/auth/forgot-password", new { email }, ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await Task.Delay(600, ct);
        factory.Emails.AnySentTo(email).ShouldBeFalse();
    }

    [Fact]
    public async Task Invited_staff_member_sets_a_password_and_is_linked_to_their_profile()
    {
        var ct = TestContext.Current.CancellationToken;
        var staffId = await _data.StaffMemberAsync(ct);
        var email = $"newbie.{TestData.Unique()}@test.local";

        var invited = await factory.Owner.PostAsJsonAsync($"/api/v1/staff/{staffId}/account/invite", new { email, role = Roles.Receptionist }, ct);
        invited.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.Owner.GetFromJsonAsync<AccountDto>($"/api/v1/staff/{staffId}/account", ct))!.Status.ShouldBe("Invited");

        var message = await factory.Emails.WaitForAsync(email);
        (message.Subject ?? string.Empty).ShouldContain("invited");
        var (_, token) = CapturingEmailTransport.LinkParameters(message);

        var client = factory.CreateAnonymousClient();
        var accepted = await client.PostAsJsonAsync("/api/auth/accept-invite", new { email, token, password = "Welcome-Aboard-1" }, ct);
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);

        var me = await client.GetFromJsonAsync<MeDto>("/api/auth/me", ct); // signed in by accepting
        me!.StaffMemberId.ShouldBe(staffId);
        me.Roles.ShouldBe([Roles.Receptionist]);
        (await factory.Owner.GetFromJsonAsync<AccountDto>($"/api/v1/staff/{staffId}/account", ct))!.Status.ShouldBe("Active");

        var again = await factory.CreateAnonymousClient().PostAsJsonAsync("/api/auth/accept-invite", new { email, token, password = "Second-Try-12" }, ct);
        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Only_owners_can_invite_managers_and_receptionists_cannot_invite_at_all()
    {
        var ct = TestContext.Current.CancellationToken;
        var staffId = await _data.StaffMemberAsync(ct);
        var managerEmail = $"manager.{TestData.Unique()}@test.local";
        await factory.CreateUserAsync(managerEmail, Roles.Manager);
        var manager = await factory.LoginAsync(managerEmail);

        var asManager = await manager.PostAsJsonAsync($"/api/v1/staff/{staffId}/account/invite", new { email = $"x.{TestData.Unique()}@test.local", role = Roles.Manager }, ct);
        asManager.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await asManager.Content.ReadAsStringAsync(ct)).ShouldContain("invite.role_not_allowed");

        var asReceptionist = await factory.Receptionist.PostAsJsonAsync($"/api/v1/staff/{staffId}/account/invite", new { email = $"y.{TestData.Unique()}@test.local", role = Roles.Staff }, ct);
        asReceptionist.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var taken = await factory.Owner.PostAsJsonAsync($"/api/v1/staff/{staffId}/account/invite", new { email = ApiFactory.OwnerEmail, role = Roles.Staff }, ct);
        taken.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Refunds_need_a_manager_and_cannot_exceed_what_was_paid()
    {
        var ct = TestContext.Current.CancellationToken;
        var (invoiceId, _) = await _data.IssuedInvoiceAsync($"refund.{TestData.Unique()}@example.com", ct);
        (await factory.Receptionist.PostAsJsonAsync($"/api/v1/invoices/{invoiceId}/payments", new { method = "Card", amount = 100m }, ct)).EnsureSuccessStatusCode();

        (await factory.Receptionist.PostAsJsonAsync($"/api/v1/invoices/{invoiceId}/refunds", new { method = "Card", amount = 10m, reason = "x" }, ct))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var refunded = await TestData.Read<RefundedDto>(await factory.Owner.PostAsJsonAsync($"/api/v1/invoices/{invoiceId}/refunds",
            new { method = "Card", amount = 30m, reason = "Chipped polish" }, ct), ct);
        refunded.RefundedAmount.ShouldBe(30m);
        refunded.RefundableAmount.ShouldBe(70m);
        refunded.Refunds.ShouldHaveSingleItem().Reason.ShouldBe("Chipped polish");

        var tooMuch = await factory.Owner.PostAsJsonAsync($"/api/v1/invoices/{invoiceId}/refunds", new { method = "Card", amount = 70.01m, reason = "x" }, ct);
        (await tooMuch.Content.ReadAsStringAsync(ct)).ShouldContain("refund.too_much");

        (await factory.Owner.PostAsJsonAsync($"/api/v1/invoices/{invoiceId}/refunds", new { method = "Card", amount = 70m, reason = "Issued by mistake" }, ct)).EnsureSuccessStatusCode();
        var voided = await TestData.Read<RefundedDto>(await factory.Owner.PostAsJsonAsync($"/api/v1/invoices/{invoiceId}/void", new { reason = "Mistake" }, ct), ct);
        voided.Status.ShouldBe("Void");
        voided.PaymentStatus.ShouldBe("Refunded");
    }

    private sealed record AccountDto(string Status, string? Email, string? Role);

    private sealed record MeDto(Guid Id, string Email, string[] Roles, Guid? StaffMemberId);

    private sealed record RefundDto(decimal Amount, string Reason);

    private sealed record RefundedDto(string Status, string PaymentStatus, decimal RefundedAmount, decimal RefundableAmount, List<RefundDto> Refunds);
}
