using System.ComponentModel.DataAnnotations;
using BeautySalon.Domain.Scheduling;

namespace BeautySalon.Api.Features.Scheduling;

/// <summary>Times are salon-local wall-clock values ("09:30"), plus the exact instant for clients that need it.</summary>
public sealed record AppointmentResponse(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    string? CustomerPhone,
    Guid StaffMemberId,
    string StaffName,
    string StaffColor,
    Guid ServiceId,
    string ServiceName,
    int DurationMinutes,
    decimal Price,
    DateOnly Date,
    TimeOnly Start,
    TimeOnly End,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    AppointmentStatus Status,
    string? Notes,
    string? CancelReason,
    uint Version,
    Guid? InvoiceId = null,
    string? InvoiceNumber = null);

public sealed record LocalRange(TimeOnly Start, TimeOnly End);

public sealed record CalendarTimeOff(Guid Id, TimeOnly Start, TimeOnly End, string? Reason);

public sealed record CalendarStaff(
    Guid Id,
    string FullName,
    string FirstName,
    string CalendarColor,
    IReadOnlyList<LocalRange> WorkingHours,
    IReadOnlyList<CalendarTimeOff> TimeOff);

public sealed record CalendarDayResponse(
    DateOnly Date,
    string TimeZone,
    IReadOnlyList<CalendarStaff> Staff,
    IReadOnlyList<AppointmentResponse> Appointments);

public sealed record StaffSlots(Guid StaffMemberId, string StaffName, string CalendarColor, IReadOnlyList<TimeOnly> Slots);

public sealed record BookAppointmentRequest(
    Guid CustomerId,
    Guid ServiceId,
    Guid StaffMemberId,
    DateOnly Date,
    TimeOnly StartTime,
    [property: StringLength(Appointment.NotesMaxLength)] string? Notes);

public sealed record RescheduleRequest(Guid StaffMemberId, DateOnly Date, TimeOnly StartTime, uint Version);

public sealed record CancelRequest([property: StringLength(Appointment.CancelReasonMaxLength)] string? Reason);

public sealed record MyDayResponse(DateOnly Date, Guid StaffMemberId, string StaffName, IReadOnlyList<AppointmentResponse> Appointments);
