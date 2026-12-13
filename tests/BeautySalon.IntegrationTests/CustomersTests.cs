using System.Net;
using System.Net.Http.Json;

namespace BeautySalon.IntegrationTests;

public class CustomersTests(ApiFactory factory)
{
    private static string Unique() => Guid.NewGuid().ToString("N")[..8];

    [Fact]
    public async Task Receptionist_can_create_update_and_archive_customers()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = factory.Receptionist;
        var last = "Katz" + Unique();

        var created = await client.PostAsJsonAsync("/api/v1/customers",
            new { firstName = "Michal", lastName = last, phone = "050-222 3344", email = "Michal@Example.com", birthDate = "1990-05-17" }, ct);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var customer = (await created.Content.ReadFromJsonAsync<CustomerDto>(ct))!;
        customer.Phone.ShouldBe("0502223344");
        customer.Email.ShouldBe("michal@example.com");
        customer.BirthDate.ShouldBe(new DateOnly(1990, 5, 17));

        var updated = await client.PutAsJsonAsync($"/api/v1/customers/{customer.Id}",
            new { firstName = "Michal", lastName = last, phone = customer.Phone, notes = "Prefers mornings", marketingConsent = true, version = customer.Version }, ct);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var afterUpdate = (await updated.Content.ReadFromJsonAsync<CustomerDto>(ct))!;
        afterUpdate.Notes.ShouldBe("Prefers mornings");
        afterUpdate.Email.ShouldBeNull();
        afterUpdate.MarketingConsent.ShouldBeTrue();

        (await client.PostAsync($"/api/v1/customers/{customer.Id}/archive", null, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var active = await client.GetFromJsonAsync<Page>($"/api/v1/customers?search={last}", ct);
        active!.Total.ShouldBe(0);
        var withArchived = await client.GetFromJsonAsync<Page>($"/api/v1/customers?search={last}&includeArchived=true", ct);
        withArchived!.Items.ShouldHaveSingleItem().IsArchived.ShouldBeTrue();
    }

    [Fact]
    public async Task Search_finds_by_full_name_phone_digits_and_email()
    {
        var ct = TestContext.Current.CancellationToken;
        var tag = Unique();
        var phone = "05" + Random.Shared.Next(10_000_000, 99_999_999);
        (await factory.Owner.PostAsJsonAsync("/api/v1/customers",
            new { firstName = "Shira", lastName = "Gold" + tag, phone, email = $"shira.{tag}@example.com" }, ct)).EnsureSuccessStatusCode();

        async Task<int> Count(string q) =>
            (await factory.Owner.GetFromJsonAsync<Page>($"/api/v1/customers?search={Uri.EscapeDataString(q)}", ct))!.Total;

        (await Count($"shira gold{tag}")).ShouldBe(1);
        (await Count($"GOLD{tag} Shira")).ShouldBe(1);
        (await Count($"{phone[..3]}-{phone[3..6]} {phone[6..]}")).ShouldBe(1); // formatted differently
        (await Count($"shira.{tag}@")).ShouldBe(1);
    }

    [Fact]
    public async Task List_is_paged()
    {
        var ct = TestContext.Current.CancellationToken;
        var tag = "Page" + Unique();
        for (var i = 0; i < 3; i++)
        {
            (await factory.Owner.PostAsJsonAsync("/api/v1/customers",
                new { firstName = $"P{i}", lastName = tag, email = $"p{i}.{tag}@example.com" }, ct)).EnsureSuccessStatusCode();
        }

        var page1 = await factory.Owner.GetFromJsonAsync<Page>($"/api/v1/customers?search={tag}&pageSize=2&page=1", ct);
        var page2 = await factory.Owner.GetFromJsonAsync<Page>($"/api/v1/customers?search={tag}&pageSize=2&page=2", ct);

        page1!.Total.ShouldBe(3);
        page1.Items.Count.ShouldBe(2);
        page2!.Items.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Customer_without_contact_details_is_rejected()
    {
        var response = await factory.Owner.PostAsJsonAsync("/api/v1/customers",
            new { firstName = "No", lastName = "Contact" }, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("customer.contact_required");
    }

    [Fact]
    public async Task Update_without_version_is_rejected()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = await factory.Owner.PostAsJsonAsync("/api/v1/customers", new { firstName = "V", lastName = "V" + Unique(), email = "v@example.com" }, ct);
        var customer = (await created.Content.ReadFromJsonAsync<CustomerDto>(ct))!;

        var response = await factory.Owner.PutAsJsonAsync($"/api/v1/customers/{customer.Id}", new { firstName = "V", lastName = "X", email = "v@example.com" }, ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Email_language_is_saved_and_validated()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = await factory.Receptionist.PostAsJsonAsync("/api/v1/customers",
            new { firstName = "Olga", lastName = "Lang" + Unique(), phone = "0507778899", preferredLanguage = "ru" }, ct);
        var customer = (await created.Content.ReadFromJsonAsync<CustomerDto>(ct))!;
        customer.PreferredLanguage.ShouldBe("ru");

        var invalid = await factory.Receptionist.PutAsJsonAsync($"/api/v1/customers/{customer.Id}",
            new { firstName = "Olga", lastName = customer.LastName, phone = customer.Phone, preferredLanguage = "fr", version = customer.Version }, ct);
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await invalid.Content.ReadAsStringAsync(ct)).ShouldContain("language.unsupported");

        var cleared = await factory.Receptionist.PutAsJsonAsync($"/api/v1/customers/{customer.Id}",
            new { firstName = "Olga", lastName = customer.LastName, phone = customer.Phone, version = customer.Version }, ct);
        (await cleared.Content.ReadFromJsonAsync<CustomerDto>(ct))!.PreferredLanguage.ShouldBeNull();
    }

    private sealed record CustomerDto(
        Guid Id, string FirstName, string LastName, string? Phone, string? Email, DateOnly? BirthDate, string? Notes,
        bool MarketingConsent, bool IsArchived, uint Version, string? PreferredLanguage = null);

    private sealed record Page(List<CustomerDto> Items, int PageSize, int Total);
}
