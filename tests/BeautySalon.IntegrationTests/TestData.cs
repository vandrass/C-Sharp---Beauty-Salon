using System.Net.Http.Json;

namespace BeautySalon.IntegrationTests;

/// <summary>Builds common test situations through the public API (each call uses fresh, unique data).</summary>
internal sealed class TestData(ApiFactory factory)
{
    public static string Unique() => Guid.NewGuid().ToString("N")[..8];

    public static readonly string Day = DateTime.UtcNow.AddDays(9).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public async Task<Guid> StaffMemberAsync(CancellationToken ct)
    {
        var r = await factory.Owner.PostAsJsonAsync("/api/v1/staff", new { firstName = "Test", lastName = Unique(), calendarColor = "#1976D2" }, ct);
        return (await Read<IdVersion>(r, ct)).Id;
    }

    /// <summary>A new 100.00, 30-minute service and a staff member who performs it, working 08:00–20:00 every day.</summary>
    public async Task<(Guid ServiceId, Guid StaffId, string ServiceName)> BookableServiceAsync(CancellationToken ct)
    {
        var owner = factory.Owner;
        var serviceName = "Svc " + Unique();
        var service = await Read<IdVersion>(await owner.PostAsJsonAsync("/api/v1/services", new { name = serviceName, durationMinutes = 30, price = 100m }, ct), ct);
        var staff = await Read<IdVersion>(await owner.PostAsJsonAsync("/api/v1/staff", new { firstName = "Portal", lastName = Unique(), calendarColor = "#1976D2" }, ct), ct);
        var days = new[] { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
        staff = await Read<IdVersion>(await owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/working-hours",
            new { periods = days.Select(d => new { day = d, start = "08:00", end = "20:00" }), version = staff.Version }, ct), ct);
        await Read<IdVersion>(await owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/services", new { serviceIds = new[] { service.Id }, version = staff.Version }, ct), ct);
        return (service.Id, staff.Id, serviceName);
    }

    /// <summary>A booked 100.00 appointment on <see cref="Day"/> 11:00 with a new service, staff member and customer.</summary>
    public async Task<Booked> BookedAppointmentAsync(string? customerEmail, CancellationToken ct, string? notes = null)
    {
        var owner = factory.Owner;
        var serviceName = "Svc " + Unique();
        var service = await Read<IdVersion>(await owner.PostAsJsonAsync("/api/v1/services", new { name = serviceName, durationMinutes = 30, price = 100m }, ct), ct);
        var staffLastName = Unique();
        var staff = await Read<IdVersion>(await owner.PostAsJsonAsync("/api/v1/staff", new { firstName = "Inv", lastName = staffLastName, calendarColor = "#1976D2" }, ct), ct);
        var days = new[] { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
        staff = await Read<IdVersion>(await owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/working-hours",
            new { periods = days.Select(d => new { day = d, start = "08:00", end = "20:00" }), version = staff.Version }, ct), ct);
        await Read<IdVersion>(await owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/services", new { serviceIds = new[] { service.Id }, version = staff.Version }, ct), ct);
        var customer = await Read<IdVersion>(await owner.PostAsJsonAsync("/api/v1/customers",
            new { firstName = "Mail", lastName = Unique(), email = customerEmail ?? $"c.{Unique()}@test.local" }, ct), ct);
        var appointment = await Read<IdVersion>(await owner.PostAsJsonAsync("/api/v1/appointments",
            new { customerId = customer.Id, serviceId = service.Id, staffMemberId = staff.Id, date = Day, startTime = "11:00", notes }, ct), ct);
        return new Booked(appointment.Id, staff.Id, $"Inv {staffLastName}", customer.Id, serviceName);
    }

    /// <summary>An issued invoice of 100.00 for a new customer with the given email.</summary>
    public async Task<(Guid InvoiceId, string Number)> IssuedInvoiceAsync(string customerEmail, CancellationToken ct)
    {
        var issued = await IssuedInvoiceDetailsAsync(customerEmail, ct);
        return (issued.InvoiceId, issued.Number);
    }

    public async Task<Issued> IssuedInvoiceDetailsAsync(string? customerEmail, CancellationToken ct, string? notes = null)
    {
        var owner = factory.Owner;
        var booked = await BookedAppointmentAsync(customerEmail, ct, notes);
        (await owner.PostAsync($"/api/v1/appointments/{booked.AppointmentId}/complete", null, ct)).EnsureSuccessStatusCode();
        var draft = await Read<IdVersion>(await owner.PostAsJsonAsync("/api/v1/invoices", new { appointmentIds = new[] { booked.AppointmentId } }, ct), ct);
        var issued = await Read<NumberDto>(await owner.PostAsJsonAsync($"/api/v1/invoices/{draft.Id}/issue", new { version = draft.Version }, ct), ct);
        return new Issued(issued.Id, issued.Number, issued.Version, booked);
    }

    public static async Task<T> Read<T>(HttpResponseMessage response, CancellationToken ct)
    {
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(ct));
        return (await response.Content.ReadFromJsonAsync<T>(ct))!;
    }

    public sealed record IdVersion(Guid Id, uint Version);

    public sealed record Booked(Guid AppointmentId, Guid StaffId, string StaffName, Guid CustomerId, string ServiceName);

    public sealed record Issued(Guid InvoiceId, string Number, uint Version, Booked Booking);

    private sealed record NumberDto(Guid Id, string Number, uint Version);
}
