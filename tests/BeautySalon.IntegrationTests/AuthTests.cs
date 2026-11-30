using System.Net;
using System.Net.Http.Json;

namespace BeautySalon.IntegrationTests;

public class AuthTests(ApiFactory factory)
{
    [Fact]
    public async Task Health_ready_reports_healthy_database()
    {
        var response = await factory.CreateAnonymousClient().GetAsync("/health/ready", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Api_requires_authentication()
    {
        var response = await factory.CreateAnonymousClient().GetAsync("/api/v1/services", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Wrong_password_is_rejected_without_revealing_the_account()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = factory.CreateAnonymousClient();

        var wrongPassword = await client.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.OwnerEmail, password = "nope-nope-nope" }, ct);
        var unknownUser = await client.PostAsJsonAsync("/api/auth/login", new { email = "ghost@test.local", password = "nope-nope-nope" }, ct);

        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknownUser.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_returns_the_signed_in_user_with_roles()
    {
        var me = await factory.Owner.GetFromJsonAsync<MeDto>("/api/auth/me", TestContext.Current.CancellationToken);

        me.ShouldNotBeNull();
        me.Email.ShouldBe(ApiFactory.OwnerEmail);
        me.Roles.ShouldContain("Owner");
    }

    [Fact]
    public async Task Auth_cookie_is_http_only_and_strict()
    {
        var response = await factory.CreateAnonymousClient().PostAsJsonAsync(
            "/api/auth/login",
            new { email = ApiFactory.ReceptionistEmail, password = ApiFactory.Password },
            TestContext.Current.CancellationToken);

        response.EnsureSuccessStatusCode();
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("salon.auth=", StringComparison.Ordinal));
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
        cookie.ShouldContain("secure", Case.Insensitive);
    }

    private sealed record MeDto(Guid Id, string Email, string DisplayName, string[] Roles);
}
