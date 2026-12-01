using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautySalon.IntegrationTests;

public class CustomerPrivacyTests(ApiFactory factory)
{
    private readonly TestData _data = new(factory);

    [Fact]
    public async Task Owner_can_export_a_customers_data_as_json()
    {
        var ct = TestContext.Current.CancellationToken;
        var email = $"export.{TestData.Unique()}@example.com";
        var issued = await _data.IssuedInvoiceDetailsAsync(email, ct, notes: "Prefers mornings");

        (await factory.Receptionist.GetAsync($"/api/v1/customers/{issued.Booking.CustomerId}/export", ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var response = await factory.Owner.GetAsync($"/api/v1/customers/{issued.Booking.CustomerId}/export", ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition!.FileName!.ShouldContain("customer-data-");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = json.RootElement;
        root.GetProperty("customer").GetProperty("email").GetString().ShouldBe(email);
        root.GetProperty("appointments")[0].GetProperty("notes").GetString().ShouldBe("Prefers mornings");
        root.GetProperty("invoices")[0].GetProperty("number").GetString().ShouldBe(issued.Number);
    }

    [Fact]
    public async Task Anonymize_erases_personal_data_but_keeps_history_and_invoice_name()
    {
        var ct = TestContext.Current.CancellationToken;
        var email = $"forget.{TestData.Unique()}@example.com";
        var issued = await _data.IssuedInvoiceDetailsAsync(email, ct, notes: "Allergic to latex");
        (await factory.Owner.PostAsJsonAsync($"/api/v1/invoices/{issued.InvoiceId}/email", new { to = email }, ct)).EnsureSuccessStatusCode();
        await factory.Emails.WaitForAsync(email);
        var customerId = issued.Booking.CustomerId;

        (await factory.Receptionist.PostAsync($"/api/v1/customers/{customerId}/anonymize", null, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var anonymized = await TestData.Read<CustomerDto>(await factory.Owner.PostAsync($"/api/v1/customers/{customerId}/anonymize", null, ct), ct);
        anonymized.FullName.ShouldBe("Anonymized customer");
        anonymized.Email.ShouldBeNull();
        anonymized.IsArchived.ShouldBeTrue();
        anonymized.IsAnonymized.ShouldBeTrue();

        var appointment = await TestData.Read<AppointmentDto>(await factory.Owner.GetAsync($"/api/v1/appointments/{issued.Booking.AppointmentId}", ct), ct);
        appointment.Notes.ShouldBeNull();
        appointment.Status.ShouldBe("Completed");

        var invoice = await TestData.Read<InvoiceDto>(await factory.Owner.GetAsync($"/api/v1/invoices/{issued.InvoiceId}", ct), ct);
        invoice.CustomerName.ShouldStartWith("Mail "); // tax invoices keep the name they were issued to
        invoice.CustomerEmail.ShouldBeNull();
        invoice.Total.ShouldBe(100m);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var payloads = await db.OutboxMessages.Select(m => m.Payload).ToListAsync(ct);
            payloads.ShouldNotContain(p => p.Contains(email, StringComparison.OrdinalIgnoreCase));
        }

        var again = await factory.Owner.PostAsync($"/api/v1/customers/{customerId}/anonymize", null, ct);
        (await again.Content.ReadAsStringAsync(ct)).ShouldContain("customer.anonymized");
        (await factory.Owner.PostAsync($"/api/v1/customers/{customerId}/restore", null, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private sealed record CustomerDto(string FullName, string? Email, bool IsArchived, bool IsAnonymized);

    private sealed record AppointmentDto(string? Notes, string Status);

    private sealed record InvoiceDto(string CustomerName, string? CustomerEmail, decimal Total);
}
