using BeautySalon.Api.Auth;
using BeautySalon.Domain.Billing;
using BeautySalon.Domain.Reporting;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Infrastructure.Documents;
using BeautySalon.Infrastructure.Persistence;
using BeautySalon.Infrastructure.Reporting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Features.Reports;

public static class ReportEndpoints
{
    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/dashboard", DashboardAsync).RequireAuthorization(Policies.BackOffice).WithTags("Reports").WithName("GetDashboard");

        var reports = app.MapGroup("/api/v1/reports").WithTags("Reports").RequireAuthorization(Policies.ReportsView);
        reports.MapGet("/revenue", RevenueAsync).WithName("GetRevenueReport");
        reports.MapGet("/revenue/export", ExportAsync).WithName("ExportRevenueReport");
        return app;
    }

    internal static async Task<Ok<RevenueReport>> RevenueAsync(
        DateOnly from, DateOnly to, AppDbContext db, ReportGrouping groupBy = ReportGrouping.Day, CancellationToken ct = default) =>
        TypedResults.Ok(await RevenueReports.BuildAsync(db, from, to, groupBy, ct));

    internal static async Task<Results<FileContentHttpResult, ProblemHttpResult>> ExportAsync(
        DateOnly from, DateOnly to, string format, AppDbContext db, ReportGrouping groupBy = ReportGrouping.Day, CancellationToken ct = default)
    {
        var kind = format.ToUpperInvariant();
        if (kind is not ("CSV" or "XLSX" or "PDF"))
        {
            return TypedResults.Problem("Format must be csv, xlsx or pdf.", statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?> { ["code"] = "report.format_invalid" });
        }

        var report = await RevenueReports.BuildAsync(db, from, to, groupBy, ct);
        return kind switch
        {
            "CSV" => TypedResults.File(RevenueReportExport.Csv(report), "text/csv; charset=utf-8", RevenueReportExport.FileName(report, "csv")),
            "XLSX" => TypedResults.File(RevenueReportExport.Xlsx(report), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", RevenueReportExport.FileName(report, "xlsx")),
            _ => TypedResults.File(RevenueReportExport.Pdf(report), "application/pdf", RevenueReportExport.FileName(report, "pdf")),
        };
    }

    /// <summary>Today at a glance. Money figures are left out for roles that may not see revenue.</summary>
    internal static async Task<Ok<DashboardResponse>> DashboardAsync(
        HttpContext http, IAuthorizationService authorization, AppDbContext db, SalonTimeZone zone, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var today = zone.LocalDate(now);
        var (dayStart, dayEnd) = zone.DayBounds(today);

        var todays = await (
            from a in db.Appointments.AsNoTracking()
            where a.StartsAt < dayEnd && a.EndsAt > dayStart
            join c in db.Customers on a.CustomerId equals c.Id
            join s in db.StaffMembers on a.StaffMemberId equals s.Id
            orderby a.StartsAt
            select new
            {
                a.Id,
                a.StartsAt,
                a.EndsAt,
                a.Status,
                a.ServiceName,
                CustomerName = c.FirstName + " " + c.LastName,
                StaffName = s.FirstName + " " + s.LastName,
                s.CalendarColor,
            }).ToListAsync(ct);

        int Count(AppointmentStatus status) => todays.Count(a => a.Status == status);
        var counts = new DashboardAppointments(
            todays.Count(a => a.Status != AppointmentStatus.Cancelled),
            Count(AppointmentStatus.Booked), Count(AppointmentStatus.CheckedIn), Count(AppointmentStatus.Completed),
            Count(AppointmentStatus.NoShow), Count(AppointmentStatus.Cancelled));

        var upcoming = todays
            .Where(a => a.EndsAt > now && a.Status is AppointmentStatus.Booked or AppointmentStatus.CheckedIn)
            .Take(6)
            .Select(a => new DashboardUpcoming(
                a.Id, TimeOnly.FromDateTime(zone.ToLocal(a.StartsAt).DateTime), TimeOnly.FromDateTime(zone.ToLocal(a.EndsAt).DateTime),
                a.CustomerName, a.ServiceName, a.StaffName, a.CalendarColor, a.Status))
            .ToList();

        var currency = await db.SalonProfiles.AsNoTracking().Select(s => s.Currency).FirstOrDefaultAsync(ct) ?? "ILS";

        DashboardMoney? money = null;
        if ((await authorization.AuthorizeAsync(http.User, Policies.ReportsView)).Succeeded)
        {
            var monthStart = new DateOnly(today.Year, today.Month, 1);
            var lastMonthStart = monthStart.AddMonths(-1);
            var since = new[] { lastMonthStart, today.AddDays(-13) }.Min();

            var issued = await db.Invoices.AsNoTracking()
                .Where(i => i.Status == InvoiceStatus.Issued && i.IssueDate >= since && i.IssueDate <= today)
                .Select(i => new { Date = i.IssueDate!.Value, i.Total, i.RefundedAmount })
                .ToListAsync(ct);
            decimal Sum(DateOnly from, DateOnly to) =>
                issued.Where(i => i.Date >= from && i.Date <= to).Sum(i => Revenue.OfInvoice(i.Total, i.RefundedAmount));

            var unpaid = await db.Invoices.AsNoTracking()
                .Where(i => i.Status == InvoiceStatus.Issued && i.PaidAmount < i.Total)
                .GroupBy(_ => 1)
                .Select(g => new { Count = g.Count(), Balance = g.Sum(i => i.Total - i.PaidAmount) })
                .FirstOrDefaultAsync(ct);

            money = new DashboardMoney(
                Sum(today, today),
                Sum(monthStart, today),
                Sum(lastMonthStart, new[] { lastMonthStart.AddDays(today.Day - 1), monthStart.AddDays(-1) }.Min()),
                unpaid?.Count ?? 0,
                unpaid?.Balance ?? 0m,
                [.. Enumerable.Range(0, 14).Select(i => today.AddDays(i - 13)).Select(d => new DashboardDay(d, Sum(d, d)))]);
        }

        return TypedResults.Ok(new DashboardResponse(today, currency, counts, upcoming, money));
    }
}
