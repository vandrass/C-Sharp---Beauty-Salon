using BeautySalon.Api.Common;

namespace BeautySalon.IntegrationTests;

/// <summary>Content-Security-Policy (ADR 0014) and the other security headers.</summary>
public class SecurityHeadersTests(ApiFactory factory)
{
    [Fact]
    public async Task Responses_carry_the_security_headers()
    {
        var response = await factory.CreateAnonymousClient().GetAsync("/health/live", TestContext.Current.CancellationToken);

        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        response.Headers.GetValues("X-Frame-Options").ShouldBe(["DENY"]);
        var csp = response.Headers.GetValues(ContentSecurityPolicy.HeaderName).ShouldHaveSingleItem();
        csp.ShouldContain("default-src 'self'");
        csp.ShouldContain("frame-ancestors 'none'");
        csp.ShouldContain("object-src 'none'");
    }

    [Fact]
    public void Inline_scripts_of_the_build_are_allowed_by_hash_and_nothing_else()
    {
        const string html = """
            <html><head><script src="main.js" type="module"></script></head>
            <body><script>document.title='x'</script></body></html>
            """;

        var csp = ContentSecurityPolicy.BuildFor(html);

        csp.ShouldContain("script-src 'self' 'sha256-0XQZ7aST49KmyfZxNvnCGVoBYcF3pv/Te/oNEavi2jU='");
        csp.Split("; ").Single(d => d.StartsWith("script-src", StringComparison.Ordinal)).ShouldNotContain("unsafe");
    }

    [Fact]
    public void Without_a_built_app_no_inline_script_is_allowed() =>
        ContentSecurityPolicy.Build(webRootPath: null).ShouldContain("script-src 'self'; ");
}
