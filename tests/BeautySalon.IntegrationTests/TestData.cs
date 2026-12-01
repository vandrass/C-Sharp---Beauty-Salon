using System.Net.Http.Json;

namespace BeautySalon.IntegrationTests;

/// <summary>Builds common test situations through the public API (each call uses fresh, unique data).</summary>
internal sealed class TestData(ApiFactory factory)
{
    public static string Unique() => Guid.NewGuid().ToString("N")[..8];

    private static readonly string Day = DateTime.UtcNow.AddDays(9).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public async Task<Guid> StaffMemberAsync(CancellationToken ct)
    {
        var r = await factory.Owner.PostAsJsonAsync("/api/v1/staff", new { firstName = "Test", lastName = Unique(), calendarColor = "#1976D2" }, ct);
        return (await Read<IdVersion>(r, ct)).Id;
    }

    /// <summary>An issued invoice of 100.00 for a new customer with the given email.</summary>
    public async Task<(Guid InvoiceId, string Number)> IssuedInvoiceAsync(string customerEmail, CancellationToken ct)
    {
        var owner = factory.Owner;
        var service = await Read<IdVersion>(await owner.PostAsJsonAsync("/api/v1/services", new { name = "Svc " + Unique(), durationMinutes = 30, price = 100m }, ct), ct);
        var staff = await Read<IdVersion>(await owner.PostAsJsonAsync("/api/v1/staff", new { firstName = "Inv", lastName = Unique(), calendarColor = "#1976D2" }, ct), ct);
        var days = new[] { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
        staff = await Read<IdVersion>(await owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/working-hours",
            new { periods = days.Select(d => new { day = d, start = "08:00", end = "20:00" }), version = staff.Version }, ct), ct);
        await Read<IdVersion>(await owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/services", new { serviceIds = new[] { service.Id }, version = staff.Version }, ct), ct);
        var customer = await Read<IdVersion>(await owner.PostAsJsonAsync("/api/v1/customers", new { firstName = "Mail", lastName = Unique(), email = customerEmail }, ct), ct);
        var appointment = await Read<IdVersion>(await owner.PostAsJsonAsync("/api/v1/appointments",
            new { customerId = customer.Id, serviceId = service.Id, staffMemberId = staff.Id, date = Day, startTime = "11:00" }, ct), ct);
        (await owner.PostAsync($"/api/v1/appointments/{appointment.Id}/complete", null, ct)).EnsureSuccessStatusCode();
        var draft = await Read<IdVersion>(await owner.PostAsJsonAsync("/api/v1/invoices", new { appointmentIds = new[] { appointment.Id } }, ct), ct);
        var issued = await Read<NumberDto>(await owner.PostAsJsonAsync($"/api/v1/invoices/{draft.Id}/issue", new { version = draft.Version }, ct), ct);
        return (issued.Id, issued.Number);
    }

    public static async Task<T> Read<T>(HttpResponseMessage response, CancellationToken ct)
    {
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(ct));
        return (await response.Content.ReadFromJsonAsync<T>(ct))!;
    }

    public sealed record IdVersion(Guid Id, uint Version);

    private sealed record NumberDto(Guid Id, string Number);
}
