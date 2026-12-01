using System.Net.Http.Json;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Infrastructure.LegacyImport;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautySalon.IntegrationTests;

/// <summary>Golden-file test: the real legacy dump imports and reconciles (ADR 0010).</summary>
public class LegacyImportTests(ApiFactory factory)
{
    private async Task<ImportReport> ImportAsync(bool dryRun, CancellationToken ct)
    {
        using var scope = factory.Services.CreateScope();
        var importer = ActivatorUtilities.CreateInstance<LegacyImporter>(scope.ServiceProvider);
        var data = LegacyData.FromDump(SqlDump.Parse(await File.ReadAllTextAsync(LegacyDump.Path, ct)));
        return await importer.ImportAsync(data, LegacyDump.Path, dryRun, ct);
    }

    private T Query<T>(Func<AppDbContext, T> query)
    {
        using var scope = factory.Services.CreateScope();
        return query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    [Fact]
    public async Task Dry_run_then_import_then_rerun_reconciles_and_is_idempotent()
    {
        var ct = TestContext.Current.CancellationToken;

        // 1. Dry run: full report, nothing saved.
        var dry = await ImportAsync(dryRun: true, ct);
        dry.DryRun.ShouldBeTrue();
        dry.Tables.Single(t => t.Table == "checks").Imported.ShouldBe(14);
        Query(db => db.LegacyImportMap.Count()).ShouldBe(0);
        Query(db => db.Invoices.Count(i => i.IsLegacy)).ShouldBe(0);

        // 2. Real import.
        var report = await ImportAsync(dryRun: false, ct);
        report.Tables.Single(t => t.Table == "customers").Imported.ShouldBe(13);
        report.Tables.Single(t => t.Table == "employees").Imported.ShouldBe(5);
        report.Tables.Single(t => t.Table == "timetable").Imported.ShouldBe(29);
        report.Tables.Single(t => t.Table == "timetable").Skipped.ShouldBe(3); // employee 6 is missing in the old database
        report.Issues.Where(i => i.Kind == IssueKinds.Skipped).ShouldAllBe(i => i.Message.Contains("Employee 6 does not exist"));
        report.LegacyRevenue.ShouldBe(5136.30m);
        report.ImportedRevenue.ShouldBe(5136.30m);
        report.Revenue.ShouldAllBe(m => m.Difference == 0);
        report.Balanced.ShouldBeFalse(); // the skipped rows need a decision before go-live

        // Receipt 38: Make Up + Hair Styling + Manicure for Dima Bobkov, 409.50 incl. 17% VAT, time fixed to 20:00.
        var receipt = Query(db => db.Invoices.Include(i => i.Lines).Include(i => i.Payments).Single(i => i.Number == "L-38"));
        receipt.IsLegacy.ShouldBeTrue();
        receipt.CustomerName.ShouldBe("Dima Bobkov");
        receipt.Total.ShouldBe(409.5m);
        receipt.TaxPercent.ShouldBe(17m);
        receipt.Lines.Select(l => (l.Description, l.Amount)).ShouldBe([("Make Up", 117m), ("Hair Styling", 175.5m), ("Manicure", 117m)], ignoreOrder: true);
        receipt.Lines.Select(l => l.StaffName).ShouldAllBe(n => n == "William Ava"); // visits on 17 Aug, paid on the 16th
        receipt.Lines.Select(l => l.ServiceDate).ShouldAllBe(d => d == new DateOnly(2021, 8, 17));
        receipt.PaidAmount.ShouldBe(409.5m);
        receipt.IssueDate.ShouldBe(new DateOnly(2021, 8, 16));
        var zone = Query(db => factory.Services.GetRequiredService<SalonTimeZone>());
        TimeOnly.FromDateTime(zone.ToLocal(receipt.IssuedAt!.Value).DateTime).ShouldBe(new TimeOnly(20, 0));

        // People and history.
        var dima = Query(db => db.Customers.Single(c => c.Email == "c12@example.com"));
        dima.Notes.ShouldBe("Address (from the old app): Zvika 123/3, Tirat HaCarmel");
        Query(db => db.StaffMembers.Single(s => s.Email == "e5@example.com").IsArchived).ShouldBeTrue(); // deleted=1
        Query(db => db.Services.Single(s => s.Name == "test2").IsArchived).ShouldBeTrue();
        var william = Query(db => db.StaffMembers.Include(s => s.Services).Single(s => s.Email == "e1@example.com"));
        william.Services.Count.ShouldBeGreaterThan(0); // services they performed in the old app
        var visits = Query(db => db.Appointments.Where(a => a.CustomerId == dima.Id).OrderBy(a => a.StartsAt).ToList());
        visits.ShouldAllBe(a => a.Status == AppointmentStatus.Completed);
        visits[0].DurationMinutes.ShouldBe(60);

        // Legacy invoices count in reports.
        var revenue = await TestData.Read<RevenueDto>(await factory.Owner.GetAsync("/api/v1/reports/revenue?from=2021-08-01&to=2021-08-31&groupBy=Month", ct), ct);
        revenue.Revenue.ShouldBeGreaterThanOrEqualTo(5136.30m);

        // 3. Re-run: nothing new, still reconciled.
        var again = await ImportAsync(dryRun: false, ct);
        again.Tables.Sum(t => t.Imported + t.Matched).ShouldBe(0);
        again.Tables.Single(t => t.Table == "checks").AlreadyImported.ShouldBe(14);
        again.ImportedRevenue.ShouldBe(5136.30m);
        Query(db => db.Invoices.Count(i => i.IsLegacy)).ShouldBe(14);

        // The app shows the latest report (Settings → Data import) and flags legacy invoices.
        var latest = await TestData.Read<ReportDto>(await factory.Owner.GetAsync("/api/v1/settings/data-import", ct), ct);
        latest.Tables.Single(t => t.Table == "checks").AlreadyImported.ShouldBe(14);
        (await factory.Receptionist.GetAsync("/api/v1/settings/data-import", ct)).StatusCode.ShouldBe(System.Net.HttpStatusCode.Forbidden);
        var invoice = await TestData.Read<InvoiceDto>(await factory.Owner.GetAsync($"/api/v1/invoices/{receipt.Id}", ct), ct);
        invoice.IsLegacy.ShouldBeTrue();
        var pdf = await factory.Owner.GetAsync($"/api/v1/invoices/{receipt.Id}/pdf", ct);
        pdf.EnsureSuccessStatusCode();
    }

    private sealed record RevenueDto(decimal Revenue);

    private sealed record ReportDto(IReadOnlyList<TableDto> Tables);

    private sealed record TableDto(string Table, int AlreadyImported);

    private sealed record InvoiceDto(bool IsLegacy);
}
