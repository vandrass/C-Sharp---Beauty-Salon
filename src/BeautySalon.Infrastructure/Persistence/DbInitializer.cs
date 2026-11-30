using BeautySalon.Domain.Catalog;
using BeautySalon.Domain.Common;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Identity;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Settings;
using BeautySalon.Domain.Staff;
using BeautySalon.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BeautySalon.Infrastructure.Persistence;

public sealed partial class DbInitializer(
    AppDbContext db,
    RoleManager<IdentityRole<Guid>> roles,
    UserManager<AppUser> users,
    IOptions<SeedOptions> options,
    TimeProvider clock,
    SalonTimeZone zone,
    ILogger<DbInitializer> logger)
{
    private readonly SeedOptions _options = options.Value;

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (_options.MigrateOnStartup)
        {
            await db.Database.MigrateAsync(ct);
        }

        foreach (var role in Roles.All)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                await roles.CreateAsync(new IdentityRole<Guid>(role));
            }
        }

        await SeedOwnerAsync();
        await SeedSettingsAsync(ct);

        if (_options.DemoData && !await db.Services.AnyAsync(ct))
        {
            db.Services.AddRange(
                Service.Create("Classic manicure", "Shape, cuticle care and polish.", 45, 90m, clock),
                Service.Create("Gel polish manicure", "Long-lasting gel polish.", 60, 140m, clock),
                Service.Create("Pedicure", null, 60, 150m, clock),
                Service.Create("Women's haircut", "Wash, cut and style.", 60, 180m, clock),
                Service.Create("Men's haircut", null, 30, 90m, clock),
                Service.Create("Massage (60 min)", "Relaxing full-body massage.", 60, 250m, clock));
            await db.SaveChangesAsync(ct);
        }

        if (_options.DemoData && !await db.StaffMembers.AnyAsync(ct))
        {
            await SeedDemoStaffAndCustomersAsync(ct);
        }

        if (_options.DemoData && !await db.Appointments.AnyAsync(ct))
        {
            await SeedDemoAppointmentsAsync(ct);
        }
    }

    /// <summary>A realistic-looking week ahead: each staff member gets a few bookings per working day.</summary>
    private async Task SeedDemoAppointmentsAsync(CancellationToken ct)
    {
        var staff = await db.StaffMembers.Where(s => s.ArchivedAt == null).ToListAsync(ct);
        var customers = await db.Customers.Where(c => c.ArchivedAt == null).OrderBy(c => c.LastName).ToListAsync(ct);
        var services = await db.Services.Where(s => s.ArchivedAt == null).ToListAsync(ct);
        if (staff.Count == 0 || customers.Count == 0)
        {
            return;
        }

        var today = zone.LocalDate(clock.GetUtcNow());
        var booked = new List<Appointment>();
        var customerIndex = 0;
        TimeOnly[] times = [new(9, 0), new(10, 30), new(12, 0), new(14, 30), new(16, 0)];

        for (var d = 0; d < 7; d++)
        {
            var date = today.AddDays(d);
            foreach (var member in staff)
            {
                var memberServices = services.Where(s => member.CanPerform(s.Id)).ToList();
                if (memberServices.Count == 0)
                {
                    continue;
                }

                foreach (var (time, i) in times.Select((t, i) => (t, i)).Where(x => (x.i + d + member.FirstName.Length) % 3 != 0))
                {
                    var customer = customers[customerIndex++ % customers.Count];
                    var service = memberServices[(i + d) % memberServices.Count];
                    var startsAt = zone.ToInstant(date, time);
                    var end = startsAt.AddMinutes(service.DurationMinutes);
                    var overlaps = booked.Exists(b =>
                        (b.StaffMemberId == member.Id || b.CustomerId == customer.Id) && b.StartsAt < end && startsAt < b.EndsAt);
                    try
                    {
                        if (overlaps)
                        {
                            continue;
                        }

                        BookingRules.EnsureCanBook(customer, member, service, startsAt, zone, [], clock);
                        booked.Add(Appointment.Book(customer, member, service, startsAt, null, clock));
                    }
                    catch (DomainException)
                    {
                        // Outside this person's hours or already in the past: just skip it.
                    }
                }
            }
        }

        db.Appointments.AddRange(booked);
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedDemoStaffAndCustomersAsync(CancellationToken ct)
    {
        var services = await db.Services.Where(s => s.ArchivedAt == null).ToListAsync(ct);
        Guid[] Ids(params string[] names) =>
            [.. services.Where(s => names.Any(n => s.Name.Contains(n, StringComparison.OrdinalIgnoreCase))).Select(s => s.Id)];

        // Israeli work week: Sunday–Thursday full days, Friday mornings.
        static IEnumerable<WorkingPeriod> Week(int startHour, int endHour)
        {
            foreach (var day in new[] { DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday })
            {
                yield return new WorkingPeriod(day, new TimeOnly(startHour, 0), new TimeOnly(endHour, 0));
            }

            yield return new WorkingPeriod(DayOfWeek.Friday, new TimeOnly(9, 0), new TimeOnly(14, 0));
        }

        var dana = StaffMember.Create(new StaffDetails("Dana", "Levi", "Nail technician", "050-1234567", "dana@salon.local", "#C2185B"), clock);
        dana.SetWorkingHours(Week(9, 17), clock);
        dana.SetServices(Ids("manicure", "pedicure"), clock);

        var noa = StaffMember.Create(new StaffDetails("Noa", "Cohen", "Hair stylist", "052-7654321", "noa@salon.local", "#7B1FA2"), clock);
        noa.SetWorkingHours(Week(10, 19), clock);
        noa.SetServices(Ids("haircut"), clock);

        var maya = StaffMember.Create(new StaffDetails("Maya", "Mizrahi", "Massage therapist", null, "maya@salon.local", "#00897B"), clock);
        maya.SetWorkingHours(
        [
            new WorkingPeriod(DayOfWeek.Sunday, new TimeOnly(9, 0), new TimeOnly(13, 0)),
            new WorkingPeriod(DayOfWeek.Sunday, new TimeOnly(15, 0), new TimeOnly(19, 0)),
            new WorkingPeriod(DayOfWeek.Tuesday, new TimeOnly(9, 0), new TimeOnly(17, 0)),
            new WorkingPeriod(DayOfWeek.Thursday, new TimeOnly(9, 0), new TimeOnly(17, 0)),
        ], clock);
        maya.SetServices(Ids("massage"), clock);

        db.StaffMembers.AddRange(dana, noa, maya);

        (string First, string Last, string? Phone, string? Email)[] people =
        [
            ("Avital", "Ben-David", "054-1112233", "avital@example.com"),
            ("Michal", "Katz", "050-2223344", null),
            ("Yael", "Shapiro", "052-3334455", "yael.s@example.com"),
            ("Tamar", "Friedman", null, "tamar.f@example.com"),
            ("Shira", "Goldberg", "053-4445566", "shira@example.com"),
            ("Ronit", "Azulay", "058-5556677", null),
            ("Daniel", "Peretz", "050-6667788", "daniel.p@example.com"),
            ("Lior", "Biton", "052-7778899", null),
        ];
        db.Customers.AddRange(people.Select(p =>
            Customer.Create(new CustomerDetails(p.First, p.Last, p.Phone, p.Email, null, null, MarketingConsent: false), clock)));

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Defaults every installation needs: a salon profile and Israeli VAT history (17% → 18% on 2025-01-01).</summary>
    private async Task SeedSettingsAsync(CancellationToken ct)
    {
        if (!await db.SalonProfiles.AnyAsync(ct))
        {
            db.SalonProfiles.Add(SalonProfile.Create(
                new SalonProfileDetails("Beauty Salon", null, null, null, null, "ILS", PricesIncludeTax: true, "Thank you for visiting!"), clock));
        }

        if (!await db.TaxRates.AnyAsync(ct))
        {
            db.TaxRates.AddRange(
                TaxRate.Create(17m, new DateOnly(2015, 10, 1), clock),
                TaxRate.Create(18m, new DateOnly(2025, 1, 1), clock));
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task SeedOwnerAsync()
    {
        if (string.IsNullOrWhiteSpace(_options.OwnerEmail) || string.IsNullOrWhiteSpace(_options.OwnerPassword))
        {
            return;
        }

        if (await users.FindByEmailAsync(_options.OwnerEmail) is not null)
        {
            return;
        }

        var owner = new AppUser
        {
            UserName = _options.OwnerEmail,
            Email = _options.OwnerEmail,
            EmailConfirmed = true,
            DisplayName = "Salon Owner",
        };

        var result = await users.CreateAsync(owner, _options.OwnerPassword);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not create owner account: " + string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        await users.AddToRoleAsync(owner, Roles.Owner);
        LogOwnerCreated(logger, _options.OwnerEmail);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Created owner account {Email}")]
    private static partial void LogOwnerCreated(ILogger logger, string email);
}
