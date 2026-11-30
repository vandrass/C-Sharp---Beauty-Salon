using BeautySalon.Domain.Scheduling;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Api.Features.Scheduling;

/// <summary>Read side: appointments joined with customer and staff names, converted to salon-local time.</summary>
internal static class AppointmentQueries
{
    public static async Task<List<AppointmentResponse>> ListAsync(
        AppDbContext db, SalonTimeZone zone, IQueryable<Appointment> appointments, CancellationToken ct)
    {
        var rows = await (
            from a in appointments
            join c in db.Customers on a.CustomerId equals c.Id
            join s in db.StaffMembers on a.StaffMemberId equals s.Id
            orderby a.StartsAt
            select new
            {
                Appointment = a,
                CustomerName = c.FirstName + " " + c.LastName,
                c.Phone,
                StaffName = s.FirstName + " " + s.LastName,
                s.CalendarColor,
            }).AsNoTracking().ToListAsync(ct);

        return rows.ConvertAll(r => ToResponse(r.Appointment, r.CustomerName, r.Phone, r.StaffName, r.CalendarColor, zone));
    }

    public static async Task<AppointmentResponse?> GetAsync(AppDbContext db, SalonTimeZone zone, Guid id, CancellationToken ct) =>
        (await ListAsync(db, zone, db.Appointments.Where(a => a.Id == id), ct)).SingleOrDefault();

    private static AppointmentResponse ToResponse(
        Appointment a, string customerName, string? customerPhone, string staffName, string staffColor, SalonTimeZone zone)
    {
        var start = zone.ToLocal(a.StartsAt);
        var end = zone.ToLocal(a.EndsAt);
        return new AppointmentResponse(
            a.Id, a.CustomerId, customerName, customerPhone, a.StaffMemberId, staffName, staffColor,
            a.ServiceId, a.ServiceName, a.DurationMinutes, a.Price,
            DateOnly.FromDateTime(start.DateTime), TimeOnly.FromDateTime(start.DateTime), TimeOnly.FromDateTime(end.DateTime),
            start, end, a.Status, a.Notes, a.CancelReason, a.Version);
    }
}
