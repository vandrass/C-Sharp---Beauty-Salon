using System.Net;
using System.Net.Http.Json;
using BeautySalon.Domain.Identity;

namespace BeautySalon.IntegrationTests;

public class ChangePasswordTests(ApiFactory factory)
{
    [Fact]
    public async Task User_can_change_password_and_sign_in_with_the_new_one()
    {
        var ct = TestContext.Current.CancellationToken;
        var email = $"stylist.{Guid.NewGuid():N}@test.local";
        await factory.CreateUserAsync(email, Roles.Staff);
        var client = await factory.LoginAsync(email);

        var wrong = await client.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = "not-my-password", newPassword = "Brand-New-Pass-1" }, ct);
        wrong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await wrong.Content.ReadAsStringAsync(ct)).ShouldContain("Current password is incorrect");

        var changed = await client.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = ApiFactory.Password, newPassword = "Brand-New-Pass-1" }, ct);
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Session continues after the change...
        (await client.GetAsync("/api/auth/me", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // ...and the new password works for a fresh sign-in.
        var fresh = factory.CreateAnonymousClient();
        (await fresh.PostAsJsonAsync("/api/auth/login", new { email, password = "Brand-New-Pass-1" }, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Too_short_password_is_rejected()
    {
        var response = await factory.Owner.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = ApiFactory.Password, newPassword = "short" }, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
