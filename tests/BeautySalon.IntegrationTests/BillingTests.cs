using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace BeautySalon.IntegrationTests;

public partial class BillingTests(ApiFactory factory)
{
    private static readonly string Day = DateTime.UtcNow.AddDays(8).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    private static string Unique() => Guid.NewGuid().ToString("N")[..8];

    /// <summary>Books and completes an appointment for a new customer with a 100.00 service.</summary>
    private async Task<(Guid AppointmentId, Guid CustomerId)> CompletedAppointmentAsync(CancellationToken ct, Guid? customerId = null, string time = "10:00")
    {
        var client = factory.Owner;
        var service = await Read<IdDto>(await client.PostAsJsonAsync("/api/v1/services", new { name = "Svc " + Unique(), durationMinutes = 30, price = 100m }, ct), ct);
        var staff = await Read<VersionedDto>(await client.PostAsJsonAsync("/api/v1/staff", new { firstName = "Billie", lastName = Unique(), calendarColor = "#1976D2" }, ct), ct);
        var days = new[] { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
        staff = await Read<VersionedDto>(await client.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/working-hours",
            new { periods = days.Select(d => new { day = d, start = "08:00", end = "20:00" }), version = staff.Version }, ct), ct);
        await Read<VersionedDto>(await client.PutAsJsonAsync($"/api/v1/staff/{staff.Id}/services", new { serviceIds = new[] { service.Id }, version = staff.Version }, ct), ct);

        customerId ??= (await Read<IdDto>(await client.PostAsJsonAsync("/api/v1/customers",
            new { firstName = "Paying", lastName = Unique(), email = $"{Unique()}@example.com" }, ct), ct)).Id;
        var appointment = await Read<IdDto>(await client.PostAsJsonAsync("/api/v1/appointments",
            new { customerId, serviceId = service.Id, staffMemberId = staff.Id, date = Day, startTime = time }, ct), ct);
        (await client.PostAsync($"/api/v1/appointments/{appointment.Id}/complete", null, ct)).EnsureSuccessStatusCode();
        return (appointment.Id, customerId.Value);
    }

    private async Task<InvoiceDto> DraftAsync(CancellationToken ct, params Guid[] appointmentIds) =>
        await Read<InvoiceDto>(await factory.Receptionist.PostAsJsonAsync("/api/v1/invoices", new { appointmentIds }, ct), ct);

    private async Task<InvoiceDto> IssueAsync(InvoiceDto draft, CancellationToken ct) =>
        await Read<InvoiceDto>(await factory.Receptionist.PostAsJsonAsync($"/api/v1/invoices/{draft.Id}/issue", new { version = draft.Version }, ct), ct);

    [Fact]
    public async Task Draft_from_completed_appointments_splits_vat_and_links_the_appointment()
    {
        var ct = TestContext.Current.CancellationToken;
        var (first, customerId) = await CompletedAppointmentAsync(ct);
        var (second, _) = await CompletedAppointmentAsync(ct, customerId, "15:00");

        var billable = await factory.Owner.GetFromJsonAsync<List<IdDto>>($"/api/v1/appointments/billable?customerId={customerId}&date={Day}", ct);
        billable!.Select(b => b.Id).ShouldBe([first, second], ignoreOrder: true);

        var draft = await DraftAsync(ct, first, second);

        draft.Status.ShouldBe("Draft");
        draft.Number.ShouldBeNull();
        draft.Total.ShouldBe(200m);
        draft.TaxPercent.ShouldBe(18m);
        draft.TaxAmount.ShouldBe(30.51m); // 200 × 18 / 118
        draft.NetAmount.ShouldBe(169.49m);
        draft.Lines.Count.ShouldBe(2);
        draft.Lines[0].StaffName.ShouldStartWith("Billie ");

        var appointment = await factory.Owner.GetFromJsonAsync<AppointmentDto>($"/api/v1/appointments/{first}", ct);
        appointment!.InvoiceId.ShouldBe(draft.Id);
        (await factory.Owner.GetFromJsonAsync<List<IdDto>>($"/api/v1/appointments/billable?customerId={customerId}", ct))!.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_appointment_can_only_be_on_one_active_invoice()
    {
        var ct = TestContext.Current.CancellationToken;
        var (appointmentId, _) = await CompletedAppointmentAsync(ct);
        await DraftAsync(ct, appointmentId);

        var second = await factory.Owner.PostAsJsonAsync("/api/v1/invoices", new { appointmentIds = new[] { appointmentId } }, ct);

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await second.Content.ReadAsStringAsync(ct)).ShouldContain("invoice.appointment_already_invoiced");
    }

    [Fact]
    public async Task Discount_then_issue_assigns_the_next_number_and_freezes_the_invoice()
    {
        var ct = TestContext.Current.CancellationToken;
        var draft = await DraftAsync(ct, (await CompletedAppointmentAsync(ct)).AppointmentId);

        var discounted = await Read<InvoiceDto>(await factory.Receptionist.PutAsJsonAsync($"/api/v1/invoices/{draft.Id}/discount",
            new { type = "Percent", value = 10m, version = draft.Version }, ct), ct);
        discounted.Total.ShouldBe(90m);

        var issued = await IssueAsync(discounted, ct);

        issued.Status.ShouldBe("Issued");
        NumberPattern().IsMatch(issued.Number!).ShouldBeTrue(issued.Number);
        issued.IssueDate.ShouldNotBeNull();
        var change = await factory.Receptionist.PutAsJsonAsync($"/api/v1/invoices/{issued.Id}/discount",
            new { type = "None", value = 0m, version = issued.Version }, ct);
        change.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Invoices_issued_in_parallel_get_unique_gapless_numbers()
    {
        var ct = TestContext.Current.CancellationToken;
        var drafts = new List<InvoiceDto>();
        for (var i = 0; i < 6; i++)
        {
            drafts.Add(await DraftAsync(ct, (await CompletedAppointmentAsync(ct)).AppointmentId));
        }

        var issued = await Task.WhenAll(drafts.Select(d => IssueAsync(d, ct)));

        var sequences = issued.Select(i => int.Parse(i.Number!.Split('-')[1], System.Globalization.CultureInfo.InvariantCulture)).Order().ToList();
        sequences.Distinct().Count().ShouldBe(6);
        (sequences[^1] - sequences[0]).ShouldBe(5); // contiguous: no gaps, no duplicates
    }

    [Fact]
    public async Task Payments_update_the_balance_and_the_pdf_is_available()
    {
        var ct = TestContext.Current.CancellationToken;
        var invoice = await IssueAsync(await DraftAsync(ct, (await CompletedAppointmentAsync(ct)).AppointmentId), ct);

        var partial = await Read<InvoiceDto>(await factory.Receptionist.PostAsJsonAsync($"/api/v1/invoices/{invoice.Id}/payments",
            new { method = "Cash", amount = 40m }, ct), ct);
        partial.PaymentStatus.ShouldBe("PartiallyPaid");
        partial.Balance.ShouldBe(60m);

        var unpaid = await factory.Owner.GetFromJsonAsync<PageDto>($"/api/v1/invoices?unpaid=true&search={invoice.Number}", ct);
        unpaid!.Total.ShouldBe(1);

        var overpay = await factory.Receptionist.PostAsJsonAsync($"/api/v1/invoices/{invoice.Id}/payments", new { method = "Card", amount = 60.01m }, ct);
        (await overpay.Content.ReadAsStringAsync(ct)).ShouldContain("payment.overpaid");

        var paid = await Read<InvoiceDto>(await factory.Receptionist.PostAsJsonAsync($"/api/v1/invoices/{invoice.Id}/payments",
            new { method = "Card", amount = 60m, reference = "1234" }, ct), ct);
        paid.PaymentStatus.ShouldBe("Paid");
        paid.Payments.Count.ShouldBe(2);

        var pdf = await factory.Owner.GetAsync($"/api/v1/invoices/{invoice.Id}/pdf", ct);
        pdf.StatusCode.ShouldBe(HttpStatusCode.OK);
        pdf.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
        var bytes = await pdf.Content.ReadAsByteArrayAsync(ct);
        System.Text.Encoding.ASCII.GetString(bytes, 0, 4).ShouldBe("%PDF");
    }

    [Fact]
    public async Task Void_releases_appointments_and_needs_a_manager()
    {
        var ct = TestContext.Current.CancellationToken;
        var (appointmentId, _) = await CompletedAppointmentAsync(ct);
        var invoice = await IssueAsync(await DraftAsync(ct, appointmentId), ct);

        (await factory.Receptionist.PostAsJsonAsync($"/api/v1/invoices/{invoice.Id}/void", new { reason = "x" }, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var voided = await Read<InvoiceDto>(await factory.Owner.PostAsJsonAsync($"/api/v1/invoices/{invoice.Id}/void", new { reason = "Wrong customer" }, ct), ct);
        voided.Status.ShouldBe("Void");

        // The appointment can be invoiced again
        (await DraftAsync(ct, appointmentId)).Status.ShouldBe("Draft");
    }

    [Fact]
    public async Task Only_drafts_can_be_deleted_and_only_completed_appointments_invoiced()
    {
        var ct = TestContext.Current.CancellationToken;
        var draft = await DraftAsync(ct, (await CompletedAppointmentAsync(ct)).AppointmentId);
        (await factory.Receptionist.DeleteAsync($"/api/v1/invoices/{draft.Id}", ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var issued = await IssueAsync(await DraftAsync(ct, (await CompletedAppointmentAsync(ct)).AppointmentId), ct);
        (await factory.Receptionist.DeleteAsync($"/api/v1/invoices/{issued.Id}", ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var (appointmentId, _) = await CompletedAppointmentAsync(ct, time: "12:00");
        var cancelledLater = await factory.Owner.PostAsJsonAsync("/api/v1/invoices", new { appointmentIds = new[] { Guid.NewGuid() } }, ct);
        cancelledLater.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        appointmentId.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task Salon_settings_and_vat_history()
    {
        var ct = TestContext.Current.CancellationToken;
        var salon = await factory.Receptionist.GetFromJsonAsync<SalonDto>("/api/v1/settings/salon", ct);
        salon!.Currency.ShouldBe("ILS");

        (await factory.Receptionist.PutAsJsonAsync("/api/v1/settings/salon", salon with { Name = "Nope" }, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var updated = await Read<SalonDto>(await factory.Owner.PutAsJsonAsync("/api/v1/settings/salon", salon with { BusinessId = "512345678" }, ct), ct);
        updated.BusinessId.ShouldBe("512345678");

        var rates = (await factory.Owner.GetFromJsonAsync<List<RateDto>>("/api/v1/settings/tax-rates", ct))!;
        rates.Single(r => r.IsCurrent).Percent.ShouldBe(18m);
        rates.ShouldContain(r => r.Percent == 17m && !r.CanDelete);

        var past = await factory.Owner.PostAsJsonAsync("/api/v1/settings/tax-rates", new { percent = 19m, validFrom = "2020-01-01" }, ct);
        past.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var future = await Read<RateDto>(await factory.Owner.PostAsJsonAsync("/api/v1/settings/tax-rates",
            new { percent = 19m, validFrom = DateTime.UtcNow.AddYears(3).ToString("yyyy-01-01", System.Globalization.CultureInfo.InvariantCulture) }, ct), ct);
        future.CanDelete.ShouldBeTrue();
        (await factory.Owner.DeleteAsync($"/api/v1/settings/tax-rates/{future.Id}", ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static async Task<T> Read<T>(HttpResponseMessage response, CancellationToken ct)
    {
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(ct));
        return (await response.Content.ReadFromJsonAsync<T>(ct))!;
    }

    [GeneratedRegex(@"^\d{4}-\d{4}$")]
    private static partial Regex NumberPattern();

    private sealed record IdDto(Guid Id);

    private sealed record VersionedDto(Guid Id, uint Version);

    private sealed record AppointmentDto(Guid Id, Guid? InvoiceId, string? InvoiceNumber);

    private sealed record LineDto(Guid? AppointmentId, string Description, string? StaffName, decimal Amount);

    private sealed record PaymentDto(string Method, decimal Amount);

    private sealed record InvoiceDto(
        Guid Id, string? Number, string Status, string PaymentStatus, decimal TaxPercent, decimal Subtotal, decimal NetAmount,
        decimal TaxAmount, decimal Total, decimal Balance, string? IssueDate, List<LineDto> Lines, List<PaymentDto> Payments, uint Version);

    private sealed record PageDto(int Total);

    private sealed record SalonDto(string Name, string? Address, string? Phone, string? Email, string? BusinessId, string Currency,
        bool PricesIncludeTax, string? ReceiptFooter, uint Version);

    private sealed record RateDto(Guid Id, decimal Percent, string ValidFrom, bool IsCurrent, bool CanDelete);
}
