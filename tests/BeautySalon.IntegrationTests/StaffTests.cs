using System.Net;
using System.Net.Http.Json;

namespace BeautySalon.IntegrationTests;

public class StaffTests(ApiFactory factory)
{
    private async Task<StaffDto> CreateStaffAsync(CancellationToken ct)
    {
        var response = await factory.Owner.PostAsJsonAsync("/api/v1/staff",
            new { firstName = "Dana", lastName = "Levi" + Guid.NewGuid().ToString("N")[..6], jobTitle = "Nails", calendarColor = "#c2185b" }, ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<StaffDto>(ct))!;
    }

    private async Task<Guid> CreateServiceAsync(CancellationToken ct)
    {
        var response = await factory.Owner.PostAsJsonAsync("/api/v1/services",
            new { name = "Svc " + Guid.NewGuid().ToString("N")[..10], durationMinutes = 30, price = 50m }, ct);
        return (await response.Content.ReadFromJsonAsync<IdDto>(ct))!.Id;
    }

    [Fact]
    public async Task Manager_sets_working_hours_with_named_days()
    {
        var ct = TestContext.Current.CancellationToken;
        var staff = await CreateStaffAsync(ct);
        staff.CalendarColor.ShouldBe("#C2185B");

        var response = await factory.Owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/working-hours", new
        {
            periods = new object[]
            {
                new { day = "Sunday", start = "09:00", end = "13:00" },
                new { day = "Sunday", start = "14:00", end = "18:00" },
                new { day = "Friday", start = "09:00", end = "14:00" },
            },
            version = staff.Version,
        }, ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = (await response.Content.ReadFromJsonAsync<StaffDto>(ct))!;
        updated.WeeklyMinutes.ShouldBe(13 * 60);
        updated.WorkingHours.Count.ShouldBe(3);
        updated.WorkingHours[0].Day.ShouldBe("Sunday");

        var listed = await factory.Receptionist.GetFromJsonAsync<List<StaffDto>>("/api/v1/staff", ct);
        listed!.Single(s => s.Id == staff.Id).WeeklyMinutes.ShouldBe(13 * 60);
    }

    [Fact]
    public async Task Overlapping_hours_return_a_business_error()
    {
        var ct = TestContext.Current.CancellationToken;
        var staff = await CreateStaffAsync(ct);

        var response = await factory.Owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/working-hours", new
        {
            periods = new object[] { new { day = "Monday", start = "09:00", end = "13:00" }, new { day = "Monday", start = "12:00", end = "15:00" } },
            version = staff.Version,
        }, ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(ct)).ShouldContain("staff.hours_overlap");
    }

    [Fact]
    public async Task Services_must_exist_and_be_active()
    {
        var ct = TestContext.Current.CancellationToken;
        var staff = await CreateStaffAsync(ct);
        var serviceId = await CreateServiceAsync(ct);

        var ok = await factory.Owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/services", new { serviceIds = new[] { serviceId }, version = staff.Version }, ct);
        ok.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = (await ok.Content.ReadFromJsonAsync<StaffDto>(ct))!;
        updated.ServiceIds.ShouldBe([serviceId]);

        var unknown = await factory.Owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/services", new { serviceIds = new[] { Guid.NewGuid() }, version = updated.Version }, ct);
        unknown.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Stale_version_is_rejected()
    {
        var ct = TestContext.Current.CancellationToken;
        var staff = await CreateStaffAsync(ct);
        var body = new { firstName = "Dana", lastName = staff.LastName, calendarColor = "#00897B", version = staff.Version };

        (await factory.Owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}", body, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.Owner.PutAsJsonAsync($"/api/v1/staff/{staff.Id}", body, ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Receptionist_cannot_manage_staff()
    {
        var response = await factory.Receptionist.PostAsJsonAsync("/api/v1/staff",
            new { firstName = "X", lastName = "Y", calendarColor = "#000000" }, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private sealed record IdDto(Guid Id);

    private sealed record PeriodDto(string Day, string Start, string End);

    private sealed record StaffDto(
        Guid Id, string FirstName, string LastName, string CalendarColor, List<PeriodDto> WorkingHours, List<Guid> ServiceIds,
        int WeeklyMinutes, bool IsArchived, uint Version);
}
