using System.Net;
using System.Net.Http.Json;
using System.Text;
using BeautySalon.Domain.Identity;

namespace BeautySalon.IntegrationTests;

public class ReportsTests(ApiFactory factory)
{
    private readonly TestData _data = new(factory);

    private async Task<string> TodayAsync(CancellationToken ct) =>
        (await TestData.Read<DashboardDto>(await factory.Owner.GetAsync("/api/v1/dashboard", ct), ct)).Date;

    [Fact]
    public async Task Revenue_report_counts_issued_invoices_minus_refunds_and_breaks_down_by_service_and_staff()
    {
        var ct = TestContext.Current.CancellationToken;
        var issued = await _data.IssuedInvoiceDetailsAsync(null, ct);
        (await factory.Owner.PostAsJsonAsync($"/api/v1/invoices/{issued.InvoiceId}/payments", new { method = "Cash", amount = 100m }, ct)).EnsureSuccessStatusCode();
        (await factory.Owner.PostAsJsonAsync($"/api/v1/invoices/{issued.InvoiceId}/refunds", new { method = "Cash", amount = 20m, reason = "Late" }, ct)).EnsureSuccessStatusCode();
        var today = await TodayAsync(ct);

        var report = await TestData.Read<ReportDto>(await factory.Owner.GetAsync($"/api/v1/reports/revenue?from={today}&to={today}&groupBy=Day", ct), ct);

        // Other tests add invoices in parallel, so check this test's own service and staff member.
        var service = report.ByService.Single(s => s.Name == issued.Booking.ServiceName);
        service.Count.ShouldBe(1);
        service.Revenue.ShouldBe(80m);
        report.ByStaff.Single(s => s.Name == issued.Booking.StaffName).Revenue.ShouldBe(80m);
        report.Periods.Single().Revenue.ShouldBe(report.Revenue);
        report.ByService.Sum(s => s.Revenue).ShouldBe(report.Revenue);
        report.Refunded.ShouldBeGreaterThanOrEqualTo(20m);
    }

    [Fact]
    public async Task Reports_need_an_owner_or_manager_and_a_valid_range()
    {
        var ct = TestContext.Current.CancellationToken;
        (await factory.Receptionist.GetAsync("/api/v1/reports/revenue?from=2026-01-01&to=2026-01-31", ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var reversed = await factory.Owner.GetAsync("/api/v1/reports/revenue?from=2026-02-01&to=2026-01-01", ct);
        reversed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await reversed.Content.ReadAsStringAsync(ct)).ShouldContain("report.range_invalid");

        var badFormat = await factory.Owner.GetAsync("/api/v1/reports/revenue/export?from=2026-01-01&to=2026-01-31&format=doc", ct);
        (await badFormat.Content.ReadAsStringAsync(ct)).ShouldContain("report.format_invalid");
    }

    [Theory]
    [InlineData("csv", "text/csv", "Service,Count")]
    [InlineData("xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "PK")]
    [InlineData("pdf", "application/pdf", "%PDF")]
    public async Task Revenue_report_exports(string format, string contentType, string starts)
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await factory.Owner.GetAsync($"/api/v1/reports/revenue/export?from=2026-01-01&to=2026-03-31&groupBy=Month&format={format}", ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe(contentType);
        response.Content.Headers.ContentDisposition!.FileName!.ShouldContain($"revenue-2026-01-01-to-2026-03-31.{format}");
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        var text = Encoding.UTF8.GetString(bytes);
        text.ShouldContain(starts);
    }

    [Fact]
    public async Task Dashboard_shows_todays_appointments_to_everyone_but_money_only_to_managers()
    {
        var ct = TestContext.Current.CancellationToken;

        var owner = await TestData.Read<DashboardDto>(await factory.Owner.GetAsync("/api/v1/dashboard", ct), ct);
        owner.Money.ShouldNotBeNull();
        owner.Money!.Last14Days.Count.ShouldBe(14);

        var desk = await TestData.Read<DashboardDto>(await factory.Receptionist.GetAsync("/api/v1/dashboard", ct), ct);
        desk.Money.ShouldBeNull();
        desk.Appointments.ShouldNotBeNull();
    }

    [Fact]
    public async Task Accounts_without_a_staff_role_cannot_read_back_office_data()
    {
        var ct = TestContext.Current.CancellationToken;
        var email = $"norole.{TestData.Unique()}@test.local";
        await factory.CreateUserAsync(email, role: null);
        var client = await factory.LoginAsync(email);

        foreach (var url in new[] { "/api/v1/customers", "/api/v1/staff", "/api/v1/services", "/api/v1/invoices", "/api/v1/dashboard", "/api/v1/settings/salon" })
        {
            (await client.GetAsync(url, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, url);
        }
    }

    [Fact]
    public async Task A_stylist_sees_and_progresses_only_their_own_appointments()
    {
        var ct = TestContext.Current.CancellationToken;
        var mine = await _data.BookedAppointmentAsync(null, ct);
        var other = await _data.BookedAppointmentAsync(null, ct);
        var email = $"stylist.{TestData.Unique()}@test.local";
        await factory.CreateUserAsync(email, Roles.Staff, mine.StaffId);
        var stylist = await factory.LoginAsync(email);

        var day = await TestData.Read<MyDayDto>(await stylist.GetAsync($"/api/v1/my/day?date={TestData.Day}", ct), ct);
        day.StaffMemberId.ShouldBe(mine.StaffId);
        day.Appointments.Select(a => a.Id).ShouldBe([mine.AppointmentId]);

        (await stylist.PostAsync($"/api/v1/appointments/{mine.AppointmentId}/check-in", null, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await stylist.PostAsync($"/api/v1/appointments/{other.AppointmentId}/check-in", null, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await stylist.PostAsJsonAsync($"/api/v1/appointments/{mine.AppointmentId}/cancel", new { reason = "x" }, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var unlinkedEmail = $"unlinked.{TestData.Unique()}@test.local";
        await factory.CreateUserAsync(unlinkedEmail, Roles.Staff);
        var unlinked = await (await factory.LoginAsync(unlinkedEmail)).GetAsync($"/api/v1/my/day?date={TestData.Day}", ct);
        unlinked.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await unlinked.Content.ReadAsStringAsync(ct)).ShouldContain("account.not_linked");
    }

    private sealed record DashboardDto(string Date, AppointmentsDto Appointments, MoneyDto? Money);

    private sealed record AppointmentsDto(int Total, int Booked);

    private sealed record MoneyDto(decimal RevenueToday, IReadOnlyList<DayDto> Last14Days);

    private sealed record DayDto(string Date, decimal Revenue);

    private sealed record ReportDto(decimal Revenue, decimal Refunded, int Invoices, IReadOnlyList<PeriodDto> Periods, IReadOnlyList<RowDto> ByService, IReadOnlyList<RowDto> ByStaff);

    private sealed record PeriodDto(string Start, decimal Revenue, int Invoices);

    private sealed record RowDto(string Name, int Count, decimal Revenue);

    private sealed record MyDayDto(Guid StaffMemberId, IReadOnlyList<IdDto> Appointments);

    private sealed record IdDto(Guid Id);
}
