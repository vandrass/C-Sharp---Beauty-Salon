using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BeautySalon.Domain.Identity;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace BeautySalon.IntegrationTests;

public class SchedulingTests(ApiFactory factory)
{
    /// <summary>A week from now: always in the future, and staff below work every day 08:00–20:00.</summary>
    private static readonly string Day = DateTime.UtcNow.AddDays(7).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static string Unique() => Guid.NewGuid().ToString("N")[..8];

    private async Task<(Guid ServiceId, Guid StaffId)> CreateStaffWithServiceAsync(CancellationToken ct, int durationMinutes = 60)
    {
        var service = await Read<IdDto>(await factory.Owner.PostAsJsonAsync("/api/v1/services",
            new { name = "Svc " + Unique(), durationMinutes, price = 100m }, ct), ct);
        var staff = await Read<StaffDto>(await factory.Owner.PostAsJsonAsync("/api/v1/staff",
            new { firstName = "Stylist", lastName = Unique(), calendarColor = "#1976D2" }, ct), ct);

        var days = new[] { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
        staff = await Read<StaffDto>(await factory.Owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/working-hours",
            new { periods = days.Select(d => new { day = d, start = "08:00", end = "20:00" }), version = staff.Version }, ct), ct);
        await Read<StaffDto>(await factory.Owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/services",
            new { serviceIds = new[] { service.Id }, version = staff.Version }, ct), ct);

        return (service.Id, staff.Id);
    }

    private async Task<Guid> CreateCustomerAsync(CancellationToken ct) =>
        (await Read<IdDto>(await factory.Owner.PostAsJsonAsync("/api/v1/customers",
            new { firstName = "Client", lastName = Unique(), email = $"{Unique()}@example.com" }, ct), ct)).Id;

    private static Task<HttpResponseMessage> Book(HttpClient client, Guid customerId, Guid serviceId, Guid staffId, string time, CancellationToken ct) =>
        client.PostAsJsonAsync("/api/v1/appointments", new { customerId, serviceId, staffMemberId = staffId, date = Day, startTime = time }, ct);

    [Fact]
    public async Task Booking_returns_local_times_and_removes_the_slot_from_availability()
    {
        var ct = TestContext.Current.CancellationToken;
        var (serviceId, staffId) = await CreateStaffWithServiceAsync(ct);
        var customerId = await CreateCustomerAsync(ct);

        var response = await Book(factory.Receptionist, customerId, serviceId, staffId, "10:00", ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var appointment = await Read<AppointmentDto>(response, ct);
        appointment.Start.ShouldBe("10:00:00");
        appointment.End.ShouldBe("11:00:00");
        appointment.Status.ShouldBe("Booked");

        var availability = await factory.Owner.GetFromJsonAsync<List<SlotsDto>>(
            $"/api/v1/availability?serviceId={serviceId}&date={Day}&staffMemberId={staffId}", ct);
        var slots = availability!.Single().Slots;
        slots.ShouldContain("09:00:00");
        slots.ShouldNotContain("09:15:00"); // would overlap 10:00
        slots.ShouldNotContain("10:00:00");
        slots.ShouldContain("11:00:00");
    }

    [Fact]
    public async Task Parallel_bookings_of_the_same_slot_let_exactly_one_through()
    {
        var ct = TestContext.Current.CancellationToken;
        var (serviceId, staffId) = await CreateStaffWithServiceAsync(ct);
        var customers = new List<Guid>();
        for (var i = 0; i < 10; i++)
        {
            customers.Add(await CreateCustomerAsync(ct));
        }

        var results = await Task.WhenAll(customers.Select(c => Book(factory.Owner, c, serviceId, staffId, "12:00", ct)));

        results.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        results.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(9);
        (await results.First(r => r.StatusCode == HttpStatusCode.Conflict).Content.ReadAsStringAsync(ct)).ShouldContain("appointment.slot_taken");
    }

    [Fact]
    public async Task Customer_cannot_be_in_two_places_at_once()
    {
        var ct = TestContext.Current.CancellationToken;
        var (serviceA, staffA) = await CreateStaffWithServiceAsync(ct);
        var (serviceB, staffB) = await CreateStaffWithServiceAsync(ct);
        var customerId = await CreateCustomerAsync(ct);

        (await Book(factory.Owner, customerId, serviceA, staffA, "14:00", ct)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var second = await Book(factory.Owner, customerId, serviceB, staffB, "14:30", ct);

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await second.Content.ReadAsStringAsync(ct)).ShouldContain("appointment.customer_busy");
    }

    [Fact]
    public async Task Booking_outside_working_hours_is_a_business_error()
    {
        var ct = TestContext.Current.CancellationToken;
        var (serviceId, staffId) = await CreateStaffWithServiceAsync(ct);

        var response = await Book(factory.Owner, await CreateCustomerAsync(ct), serviceId, staffId, "19:30", ct); // ends 20:30

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(ct)).ShouldContain("appointment.outside_working_hours");
    }

    [Fact]
    public async Task Cancelling_frees_the_slot_and_status_flow_is_enforced()
    {
        var ct = TestContext.Current.CancellationToken;
        var (serviceId, staffId) = await CreateStaffWithServiceAsync(ct);
        var first = await Read<AppointmentDto>(await Book(factory.Owner, await CreateCustomerAsync(ct), serviceId, staffId, "15:00", ct), ct);

        var cancelled = await Read<AppointmentDto>(await factory.Owner.PostAsJsonAsync($"/api/v1/appointments/{first.Id}/cancel", new { reason = "Sick" }, ct), ct);
        cancelled.Status.ShouldBe("Cancelled");
        cancelled.CancelReason.ShouldBe("Sick");

        var second = await Book(factory.Owner, await CreateCustomerAsync(ct), serviceId, staffId, "15:00", ct);
        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        var secondId = (await Read<AppointmentDto>(second, ct)).Id;

        (await factory.Owner.PostAsync($"/api/v1/appointments/{secondId}/check-in", null, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.Owner.PostAsync($"/api/v1/appointments/{secondId}/complete", null, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var again = await factory.Owner.PostAsJsonAsync($"/api/v1/appointments/{secondId}/cancel", new { reason = (string?)null }, ct);
        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await again.Content.ReadAsStringAsync(ct)).ShouldContain("appointment.invalid_status");
    }

    [Fact]
    public async Task Reschedule_moves_the_appointment_and_checks_the_version()
    {
        var ct = TestContext.Current.CancellationToken;
        var (serviceId, staffId) = await CreateStaffWithServiceAsync(ct);
        var booked = await Read<AppointmentDto>(await Book(factory.Owner, await CreateCustomerAsync(ct), serviceId, staffId, "09:00", ct), ct);

        var moved = await factory.Owner.PostAsJsonAsync($"/api/v1/appointments/{booked.Id}/reschedule",
            new { staffMemberId = staffId, date = Day, startTime = "16:30", version = booked.Version }, ct);
        moved.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Read<AppointmentDto>(moved, ct)).Start.ShouldBe("16:30:00");

        var stale = await factory.Owner.PostAsJsonAsync($"/api/v1/appointments/{booked.Id}/reschedule",
            new { staffMemberId = staffId, date = Day, startTime = "17:30", version = booked.Version }, ct);
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Time_off_reports_conflicts_blocks_booking_and_shows_in_the_calendar()
    {
        var ct = TestContext.Current.CancellationToken;
        var (serviceId, staffId) = await CreateStaffWithServiceAsync(ct);
        await Book(factory.Owner, await CreateCustomerAsync(ct), serviceId, staffId, "10:00", ct);

        var created = await factory.Owner.PostAsJsonAsync($"/api/v1/staff/{staffId}/time-off",
            new { startDate = Day, endDate = Day, startTime = "09:00", endTime = "13:00", reason = "Dentist" }, ct);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var timeOff = await Read<TimeOffDto>(created, ct);
        timeOff.ConflictingAppointments.ShouldBe(1);
        timeOff.AllDay.ShouldBeFalse();

        var blocked = await Book(factory.Owner, await CreateCustomerAsync(ct), serviceId, staffId, "11:00", ct);
        (await blocked.Content.ReadAsStringAsync(ct)).ShouldContain("appointment.staff_time_off");

        var day = await factory.Receptionist.GetFromJsonAsync<CalendarDto>($"/api/v1/calendar?date={Day}", ct);
        var column = day!.Staff.Single(s => s.Id == staffId);
        column.WorkingHours.ShouldHaveSingleItem().Start.ShouldBe("08:00:00");
        column.TimeOff.ShouldHaveSingleItem().Reason.ShouldBe("Dentist");
        day.Appointments.Count(a => a.StaffMemberId == staffId).ShouldBe(1);

        (await factory.Owner.DeleteAsync($"/api/v1/staff/{staffId}/time-off/{timeOff.Id}", ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Whole_day_time_off_round_trips()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, staffId) = await CreateStaffWithServiceAsync(ct);

        var timeOff = await Read<TimeOffDto>(await factory.Owner.PostAsJsonAsync($"/api/v1/staff/{staffId}/time-off",
            new { startDate = Day, endDate = Day, reason = "Vacation" }, ct), ct);

        timeOff.AllDay.ShouldBeTrue();
        timeOff.StartDate.ShouldBe(Day);
        timeOff.EndDate.ShouldBe(Day);
    }

    [Fact]
    public async Task Staff_role_can_view_the_calendar_but_not_book()
    {
        var ct = TestContext.Current.CancellationToken;
        var email = $"tech.{Unique()}@test.local";
        await factory.CreateUserAsync(email, Roles.Staff);
        var staffUser = await factory.LoginAsync(email);

        (await staffUser.GetAsync($"/api/v1/calendar?date={Day}", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var (serviceId, staffId) = await CreateStaffWithServiceAsync(ct);
        (await Book(staffUser, await CreateCustomerAsync(ct), serviceId, staffId, "10:00", ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Calendar_hub_notifies_clients_when_an_appointment_is_booked()
    {
        var ct = TestContext.Current.CancellationToken;
        var (serviceId, staffId) = await CreateStaffWithServiceAsync(ct);
        var customerId = await CreateCustomerAsync(ct);

        var cookie = await LoginCookieAsync(ct);
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "hubs/calendar"), o =>
            {
                o.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling;
                o.Headers["Cookie"] = cookie;
            })
            .Build();

        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        // Other tests run in parallel and book on other dates: wait for the event about *our* day.
        connection.On<JsonElement>("calendarChanged", e =>
        {
            if (e.GetProperty("dates").EnumerateArray().Any(d => d.GetString() == Day))
            {
                received.TrySetResult(e);
            }
        });
        await connection.StartAsync(ct);

        (await Book(factory.Owner, customerId, serviceId, staffId, "18:00", ct)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var evt = await received.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
        evt.GetProperty("dates").EnumerateArray().Select(d => d.GetString()).ShouldContain(Day);
    }

    private async Task<string> LoginCookieAsync(CancellationToken ct)
    {
        var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.OwnerEmail, password = ApiFactory.Password }, ct);
        response.EnsureSuccessStatusCode();
        return response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("salon.auth=", StringComparison.Ordinal)).Split(';')[0];
    }

    private static async Task<T> Read<T>(HttpResponseMessage response, CancellationToken ct)
    {
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(ct));
        return (await response.Content.ReadFromJsonAsync<T>(ct))!;
    }

    private sealed record IdDto(Guid Id);

    private sealed record StaffDto(Guid Id, uint Version);

    private sealed record AppointmentDto(Guid Id, Guid StaffMemberId, string Start, string End, string Status, string? CancelReason, uint Version);

    private sealed record SlotsDto(Guid StaffMemberId, List<string> Slots);

    private sealed record TimeOffDto(Guid Id, string StartDate, string EndDate, bool AllDay, int ConflictingAppointments);

    private sealed record RangeDto(string Start, string End);

    private sealed record TimeOffColumnDto(string? Reason);

    private sealed record CalendarStaffDto(Guid Id, List<RangeDto> WorkingHours, List<TimeOffColumnDto> TimeOff);

    private sealed record CalendarDto(List<CalendarStaffDto> Staff, List<AppointmentDto> Appointments);
}
