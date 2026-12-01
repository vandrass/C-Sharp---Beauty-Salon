using BeautySalon.Domain.Scheduling;

namespace BeautySalon.Api.Features.Reports;

public sealed record DashboardResponse(
    DateOnly Date,
    string Currency,
    DashboardAppointments Appointments,
    IReadOnlyList<DashboardUpcoming> Upcoming,
    DashboardMoney? Money);

/// <summary>Today's appointments by status (cancelled ones are counted separately, not in <see cref="Total"/>).</summary>
public sealed record DashboardAppointments(int Total, int Booked, int CheckedIn, int Completed, int NoShow, int Cancelled);

public sealed record DashboardUpcoming(
    Guid Id, TimeOnly StartTime, TimeOnly EndTime, string CustomerName, string ServiceName, string StaffName, string StaffColor, AppointmentStatus Status);

/// <summary>
/// Only for roles that may see revenue (Owner, Manager). <see cref="RevenueLastMonthToDate"/> covers the same days of last
/// month as this month so far (1st to today's day number), so early in the month the comparison is fair.
/// </summary>
public sealed record DashboardMoney(
    decimal RevenueToday,
    decimal RevenueThisMonth,
    decimal RevenueLastMonthToDate,
    int UnpaidInvoices,
    decimal UnpaidBalance,
    IReadOnlyList<DashboardDay> Last14Days);

public sealed record DashboardDay(DateOnly Date, decimal Revenue);
