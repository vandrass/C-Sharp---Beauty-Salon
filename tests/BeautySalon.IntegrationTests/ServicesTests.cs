using System.Net;
using System.Net.Http.Json;

namespace BeautySalon.IntegrationTests;

public class ServicesTests(ApiFactory factory)
{
    private static string UniqueName(string prefix) => $"{prefix} {Guid.NewGuid().ToString("N")[..12]}";

    [Fact]
    public async Task Owner_can_create_read_update_and_archive_a_service()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = factory.Owner;
        var name = UniqueName("Gel manicure");

        var created = await client.PostAsJsonAsync("/api/v1/services", new { name, description = "Gel", durationMinutes = 60, price = 120.50m }, ct);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var service = (await created.Content.ReadFromJsonAsync<ServiceDto>(ct))!;
        created.Headers.Location!.ToString().ShouldBe($"/api/v1/services/{service.Id}");

        var fetched = await client.GetFromJsonAsync<ServiceDto>($"/api/v1/services/{service.Id}", ct);
        fetched!.Price.ShouldBe(120.50m);

        var updated = await client.PutAsJsonAsync(
            $"/api/v1/services/{service.Id}",
            new { name, description = "Gel polish", durationMinutes = 75, price = 130m, version = fetched.Version }, ct);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var afterUpdate = (await updated.Content.ReadFromJsonAsync<ServiceDto>(ct))!;
        afterUpdate.DurationMinutes.ShouldBe(75);
        afterUpdate.Version.ShouldNotBe(fetched.Version);

        var archived = await client.PostAsync($"/api/v1/services/{service.Id}/archive", null, ct);
        archived.StatusCode.ShouldBe(HttpStatusCode.OK);

        var active = await client.GetFromJsonAsync<ServiceDto[]>("/api/v1/services", ct);
        active!.ShouldNotContain(s => s.Id == service.Id);

        var all = await client.GetFromJsonAsync<ServiceDto[]>("/api/v1/services?includeArchived=true", ct);
        all!.Single(s => s.Id == service.Id).IsArchived.ShouldBeTrue();
    }

    [Fact]
    public async Task Search_matches_name_case_insensitively_and_treats_wildcards_literally()
    {
        var ct = TestContext.Current.CancellationToken;
        var token = Guid.NewGuid().ToString("N")[..8];
        await factory.Owner.PostAsJsonAsync("/api/v1/services", new { name = $"Brow {token} Tint", durationMinutes = 30, price = 50m }, ct);

        var hits = await factory.Owner.GetFromJsonAsync<ServiceDto[]>($"/api/v1/services?search={token.ToUpperInvariant()}", ct);
        var wildcard = await factory.Owner.GetFromJsonAsync<ServiceDto[]>("/api/v1/services?search=%25", ct);

        hits!.ShouldHaveSingleItem().Name.ShouldContain(token);
        wildcard!.ShouldBeEmpty();
    }

    [Fact]
    public async Task Receptionist_can_read_but_not_change_the_catalog()
    {
        var ct = TestContext.Current.CancellationToken;

        var list = await factory.Receptionist.GetAsync("/api/v1/services", ct);
        var create = await factory.Receptionist.PostAsJsonAsync("/api/v1/services", new { name = UniqueName("Nope"), durationMinutes = 30, price = 10m }, ct);

        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        create.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Duplicate_active_name_is_rejected_case_insensitively()
    {
        var ct = TestContext.Current.CancellationToken;
        var name = UniqueName("Pedicure");

        (await factory.Owner.PostAsJsonAsync("/api/v1/services", new { name, durationMinutes = 60, price = 100m }, ct)).EnsureSuccessStatusCode();
        var duplicate = await factory.Owner.PostAsJsonAsync("/api/v1/services", new { name = name.ToUpperInvariant(), durationMinutes = 60, price = 100m }, ct);

        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await duplicate.Content.ReadAsStringAsync(ct)).ShouldContain("service.name_taken");
    }

    [Fact]
    public async Task Stale_version_is_rejected_with_conflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var name = UniqueName("Haircut");
        var created = await factory.Owner.PostAsJsonAsync("/api/v1/services", new { name, durationMinutes = 30, price = 80m }, ct);
        var service = (await created.Content.ReadFromJsonAsync<ServiceDto>(ct))!;

        var first = await factory.Owner.PutAsJsonAsync($"/api/v1/services/{service.Id}", new { name, durationMinutes = 30, price = 85m, version = service.Version }, ct);
        var second = await factory.Owner.PutAsJsonAsync($"/api/v1/services/{service.Id}", new { name, durationMinutes = 30, price = 90m, version = service.Version }, ct);

        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Invalid_input_returns_validation_problem()
    {
        var ct = TestContext.Current.CancellationToken;

        var shape = await factory.Owner.PostAsJsonAsync("/api/v1/services", new { name = "", durationMinutes = 1, price = -5m }, ct);
        var rule = await factory.Owner.PostAsJsonAsync("/api/v1/services", new { name = UniqueName("Odd"), durationMinutes = 33, price = 5m }, ct);

        shape.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        rule.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await rule.Content.ReadAsStringAsync(ct)).ShouldContain("service.invalid_duration");
    }

    [Fact]
    public async Task Unknown_service_returns_not_found()
    {
        var response = await factory.Owner.GetAsync($"/api/v1/services/{Guid.NewGuid()}", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private sealed record ServiceDto(Guid Id, string Name, string? Description, int DurationMinutes, decimal Price, bool IsArchived, uint Version);
}
