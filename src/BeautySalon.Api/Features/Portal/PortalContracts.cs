using System.ComponentModel.DataAnnotations;
using BeautySalon.Domain.Common;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Settings;

namespace BeautySalon.Api.Features.Portal;

/// <summary>What a visitor needs before signing in: contact details, opening hours and the online booking rules.</summary>
public sealed record PublicSalonResponse(
    string Name, string? Address, string? Phone, string? Email, string Currency, string TimeZone,
    IReadOnlyList<OpeningHours> OpeningHours, OnlineBookingRulesResponse Booking);

/// <param name="Day">Weekday; days with no staff working are left out (closed).</param>
public sealed record OpeningHours(DayOfWeek Day, TimeOnly Opens, TimeOnly Closes);

/// <summary>Only first names are public: customers choose "Dana", the back office knows "Dana Levi".</summary>
public sealed record PublicStaff(Guid Id, string FirstName);

public sealed record PublicServiceResponse(
    Guid Id, string Name, string? Description, int DurationMinutes, decimal Price, IReadOnlyList<PublicStaff> Staff);

public sealed record PublicSlotsResponse(DateOnly Date, IReadOnlyList<PublicStaffSlots> Staff);

public sealed record PublicStaffSlots(Guid StaffMemberId, string FirstName, IReadOnlyList<TimeOnly> Slots);

public sealed record OnlineBookingRulesResponse(
    bool Enabled, int MaxDaysAhead, int MinNoticeMinutes, int CancellationHours, bool RequiresApproval, uint Version)
{
    public static OnlineBookingRulesResponse From(OnlineBookingPolicy p) =>
        new(p.Enabled, p.MaxDaysAhead, p.MinNoticeMinutes, p.CancellationHours, p.RequiresApproval, p.Version);
}

public sealed record UpdateOnlineBookingRequest(
    bool Enabled, int MaxDaysAhead, int MinNoticeMinutes, int CancellationHours, bool RequiresApproval, uint Version);

public sealed record SignUpRequest(
    [property: Required, StringLength(Customer.NameMaxLength)] string FirstName,
    [property: Required, StringLength(Customer.NameMaxLength)] string LastName,
    [property: Required, EmailAddress, StringLength(254)] string Email,
    [property: StringLength(30)] string? Phone,
    [property: Required, StringLength(128, MinimumLength = 10)] string Password,
    bool MarketingConsent,
    [property: StringLength(Languages.MaxLength)] string? Language = null);

public sealed record ConfirmEmailRequest([property: Required, EmailAddress] string Email, [property: Required] string Token);

public sealed record ResendConfirmationRequest([property: Required, EmailAddress] string Email);

/// <param name="StaffMemberId">Null means "anyone": the first staff member free at that time.</param>
public sealed record OnlineBookingRequest(Guid ServiceId, Guid? StaffMemberId, DateOnly Date, TimeOnly StartTime);

public sealed record CancelOnlineRequest([property: StringLength(Appointment.CancelReasonMaxLength)] string? Reason);

public sealed record MyAppointment(
    Guid Id, string ServiceName, DateOnly Date, TimeOnly StartTime, TimeOnly EndTime, string StaffFirstName, decimal Price,
    AppointmentStatus Status, bool CanCancel, bool BookedOnline);

public sealed record MyAppointmentsResponse(
    string Currency, int CancellationHours, IReadOnlyList<MyAppointment> Upcoming, IReadOnlyList<MyAppointment> Past);
