using System.Globalization;
using System.Text.Json;
using BeautySalon.Domain.Billing;
using BeautySalon.Domain.Catalog;
using BeautySalon.Domain.Common;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Staff;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Infrastructure.LegacyImport;

/// <summary>
/// Imports the old app's data through the domain model, in one transaction (ADR 0010):
/// services → staff → customers → appointments → receipts. Idempotent: rows already in <c>legacy_import_map</c>
/// are skipped, and existing records with the same name/email/phone are linked instead of duplicated.
/// A dry run does everything, builds the report, then rolls back.
/// </summary>
public sealed class LegacyImporter(AppDbContext db, SalonTimeZone zone, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ImportReport> ImportAsync(LegacyData data, string source, bool dryRun, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        var startedAt = clock.GetUtcNow();
        ImportReport? report = null;

        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var run = new Run(db, zone, clock, data);
            await run.ExecuteAsync(ct);
            report = await run.ReportAsync(source, dryRun, startedAt, ct);

            if (dryRun)
            {
                await tx.RollbackAsync(ct);
                return;
            }

            db.LegacyImportRuns.Add(new LegacyImportRun
            {
                StartedAt = startedAt,
                FinishedAt = report.FinishedAt,
                SourceFile = Path.GetFileName(source),
                Report = JsonSerializer.Serialize(report, Json),
            });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });

        db.ChangeTracker.Clear();
        return report!;
    }

    /// <summary>The latest real import's report, for Settings → Data import.</summary>
    public static async Task<ImportReport?> LatestAsync(AppDbContext db, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        var json = await db.LegacyImportRuns.AsNoTracking().OrderByDescending(r => r.StartedAt).Select(r => r.Report).FirstOrDefaultAsync(ct);
        return json is null ? null : JsonSerializer.Deserialize<ImportReport>(json, Json);
    }

    private sealed class Run(AppDbContext db, SalonTimeZone zone, TimeProvider clock, LegacyData data)
    {
        private readonly Dictionary<(string Source, string Key), Guid> _map = [];
        private readonly Dictionary<string, Counter> _counts = [];
        private readonly List<ImportIssue> _issues = [];
        private readonly Dictionary<int, Service> _services = [];
        private readonly Dictionary<int, StaffMember> _staff = [];
        private readonly Dictionary<int, Customer> _customers = [];
        private readonly List<(Guid Staff, Guid Customer, DateTimeOffset Start, DateTimeOffset End)> _busy = [];
        private readonly List<Action> _archiveAfterwards = [];

        public async Task ExecuteAsync(CancellationToken ct)
        {
            foreach (var m in await db.LegacyImportMap.AsNoTracking().ToListAsync(ct))
            {
                _map[(m.Source, m.LegacyKey)] = m.EntityId;
            }

            await ServicesAsync(ct);
            await StaffAsync(ct);
            await CustomersAsync(ct);
            await db.SaveChangesAsync(ct);

            await VisitsAsync(ct);
            await db.SaveChangesAsync(ct);

            await ChecksAsync(ct);
            foreach (var archive in _archiveAfterwards)
            {
                archive(); // only after their history is in (archived people can't get new bookings)
            }

            await db.SaveChangesAsync(ct);
            Notes();
        }

        private async Task ServicesAsync(CancellationToken ct)
        {
            var existing = await db.Services.ToListAsync(ct);
            foreach (var legacy in data.Services)
            {
                var key = Key(legacy.Id);
                var count = Count("services", data.Services.Count);
                if (await MappedAsync<Service>("services", key, ct) is { } mapped)
                {
                    _services[legacy.Id] = mapped;
                    count.AlreadyImported++;
                    continue;
                }

                var same = existing.Find(s => string.Equals(s.Name, legacy.Name, StringComparison.OrdinalIgnoreCase));
                if (same is not null)
                {
                    Link("services", key, same, legacy.Id, _services);
                    count.Matched++;
                    continue;
                }

                var minutes = LegacyRules.Duration(legacy.Minutes);
                if (minutes != legacy.Minutes)
                {
                    Issue("services", key, IssueKinds.Adjusted, $"\"{legacy.Name}\": duration {legacy.Minutes} min rounded to {minutes} min.");
                }

                try
                {
                    var service = Service.Create(legacy.Name, null, minutes, legacy.Price, clock);
                    db.Services.Add(service);
                    existing.Add(service);
                    Link("services", key, service, legacy.Id, _services);
                    count.Imported++;
                    if (legacy.Deleted)
                    {
                        _archiveAfterwards.Add(() => service.Archive(clock));
                    }
                }
                catch (DomainException e)
                {
                    Skip(count, "services", key, $"\"{legacy.Name}\": {e.Message}");
                }
            }
        }

        private async Task StaffAsync(CancellationToken ct)
        {
            var existing = await db.StaffMembers.ToListAsync(ct);
            var colorIndex = existing.Count;
            foreach (var legacy in data.Employees)
            {
                var key = Key(legacy.Id);
                var count = Count("employees", data.Employees.Count);
                if (await MappedAsync<StaffMember>("employees", key, ct) is { } mapped)
                {
                    _staff[legacy.Id] = mapped;
                    count.AlreadyImported++;
                    continue;
                }

                var email = Safe(() => Guard.OptionalEmail(legacy.Email, "x"));
                var same = existing.Find(s =>
                    (email is not null && string.Equals(s.Email, email, StringComparison.OrdinalIgnoreCase))
                    || (string.Equals(s.FirstName, legacy.FirstName, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(s.LastName, legacy.LastName, StringComparison.OrdinalIgnoreCase)));
                if (same is not null)
                {
                    Link("employees", key, same, legacy.Id, _staff);
                    count.Matched++;
                    continue;
                }

                try
                {
                    var color = LegacyRules.StaffColors[colorIndex++ % LegacyRules.StaffColors.Count];
                    var staff = StaffMember.Create(
                        new StaffDetails(legacy.FirstName, legacy.LastName, null, Safe(() => Guard.OptionalPhone(legacy.Phone, "x")), email, color), clock);
                    db.StaffMembers.Add(staff);
                    existing.Add(staff);
                    Link("employees", key, staff, legacy.Id, _staff);
                    count.Imported++;
                    if (legacy.Deleted)
                    {
                        _archiveAfterwards.Add(() => staff.Archive(clock));
                    }
                }
                catch (DomainException e)
                {
                    Skip(count, "employees", key, $"{legacy.FirstName} {legacy.LastName}: {e.Message}");
                }
            }
        }

        private async Task CustomersAsync(CancellationToken ct)
        {
            var existing = await db.Customers.Where(c => c.AnonymizedAt == null).ToListAsync(ct);
            foreach (var legacy in data.Customers)
            {
                var key = Key(legacy.Id);
                var count = Count("customers", data.Customers.Count);
                if (await MappedAsync<Customer>("customers", key, ct) is { } mapped)
                {
                    _customers[legacy.Id] = mapped;
                    count.AlreadyImported++;
                    continue;
                }

                var email = Safe(() => Guard.OptionalEmail(legacy.Email, "x"));
                var phone = Safe(() => Guard.OptionalPhone(legacy.Phone, "x"));
                var same = existing.Find(c =>
                    (email is not null && string.Equals(c.Email, email, StringComparison.OrdinalIgnoreCase))
                    || (phone is not null && c.Phone == phone));
                if (same is not null)
                {
                    Link("customers", key, same, legacy.Id, _customers);
                    count.Matched++;
                    Issue("customers", key, IssueKinds.Info, $"{legacy.FirstName} {legacy.LastName} matched existing customer {same.FullName}.");
                    continue;
                }

                var details = new CustomerDetails(
                    legacy.FirstName, legacy.LastName, phone, email, legacy.BirthDate,
                    LegacyRules.AddressNote(legacy.Street, legacy.House, legacy.Apartment, legacy.City), MarketingConsent: false);
                Customer customer;
                try
                {
                    customer = Customer.Create(details, clock);
                }
                catch (DomainException e) when (e.Code == "customer.birth_date_invalid")
                {
                    customer = Customer.Create(details with { BirthDate = null }, clock);
                    Issue("customers", key, IssueKinds.Adjusted, $"{legacy.FirstName} {legacy.LastName}: birth date {legacy.BirthDate} dropped ({e.Message})");
                }
                catch (DomainException e)
                {
                    Skip(count, "customers", key, $"{legacy.FirstName} {legacy.LastName}: {e.Message}");
                    continue;
                }

                db.Customers.Add(customer);
                existing.Add(customer);
                Link("customers", key, customer, legacy.Id, _customers);
                count.Imported++;
                if (legacy.Deleted)
                {
                    _archiveAfterwards.Add(() => customer.Archive(clock));
                }
            }
        }

        private async Task VisitsAsync(CancellationToken ct)
        {
            if (data.Visits.Count > 0)
            {
                var from = zone.DayBounds(data.Visits.Min(v => v.Date)).Start;
                var to = zone.DayBounds(data.Visits.Max(v => v.Date)).End;
                _busy.AddRange((await db.Appointments.AsNoTracking()
                    .Where(a => a.StartsAt < to && a.EndsAt > from && AppointmentStatuses.Blocking.Contains(a.Status))
                    .Select(a => new { a.StaffMemberId, a.CustomerId, a.StartsAt, a.EndsAt })
                    .ToListAsync(ct)).Select(a => (a.StaffMemberId, a.CustomerId, a.StartsAt, a.EndsAt)));
            }

            var performed = new Dictionary<StaffMember, HashSet<Guid>>();
            foreach (var visit in data.Visits.OrderBy(v => v.Date).ThenBy(v => v.Start))
            {
                var key = visit.Key;
                var count = Count("timetable", data.Visits.Count);
                if (_map.ContainsKey(("timetable", key)))
                {
                    count.AlreadyImported++;
                    continue;
                }

                var missing = MissingReferences(visit);
                if (missing is not null)
                {
                    Skip(count, "timetable", key, missing);
                    continue;
                }

                var customer = _customers[visit.CustomerId];
                var staff = _staff[visit.EmployeeId];
                var service = _services[visit.ServiceId];

                try
                {
                    var start = zone.ToInstant(visit.Date, visit.Start);
                    var end = zone.ToInstant(visit.Date, visit.End);
                    if (_busy.Exists(b => (b.Staff == staff.Id || b.Customer == customer.Id) && b.Start < end && start < b.End))
                    {
                        Skip(count, "timetable", key, "Overlaps another appointment of the same staff member or customer (the old app allowed it).");
                        continue;
                    }

                    var appointment = Appointment.ImportLegacy(customer, staff, service, start, end, clock);
                    db.Appointments.Add(appointment);
                    _busy.Add((staff.Id, customer.Id, start, end));
                    Map("timetable", key, appointment.Id);
                    count.Imported++;
                    if (!performed.TryGetValue(staff, out var ids))
                    {
                        performed[staff] = ids = [.. staff.Services.Select(s => s.ServiceId)];
                    }

                    ids.Add(service.Id);
                }
                catch (DomainException e)
                {
                    Skip(count, "timetable", key, e.Message);
                }
            }

            foreach (var (staff, ids) in performed)
            {
                if (!ids.SetEquals(staff.Services.Select(s => s.ServiceId)))
                {
                    staff.SetServices(ids, clock); // they did it in the old app, so they can do it now
                }
            }
        }

        /// <summary>Says which reference is missing and whether it was absent from the old database or not imported.</summary>
        private string? MissingReferences(LegacyVisit visit)
        {
            string? Describe(string what, int id, bool imported, bool inDump) =>
                imported ? null : inDump ? $"{what} {id} was not imported (see its issue)" : $"{what} {id} does not exist in the old database";

            var problems = new[]
            {
                Describe("Customer", visit.CustomerId, _customers.ContainsKey(visit.CustomerId), data.Customers.Any(c => c.Id == visit.CustomerId)),
                Describe("Employee", visit.EmployeeId, _staff.ContainsKey(visit.EmployeeId), data.Employees.Any(e => e.Id == visit.EmployeeId)),
                Describe("Service", visit.ServiceId, _services.ContainsKey(visit.ServiceId), data.Services.Any(s => s.Id == visit.ServiceId)),
            }.OfType<string>().ToList();
            return problems.Count == 0 ? null : string.Join("; ", problems) + ".";
        }

        private async Task ChecksAsync(CancellationToken ct)
        {
            var salon = await db.SalonProfiles.AsNoTracking().FirstOrDefaultAsync(ct);
            var vat = data.VatPercent ?? 17m;
            var servicesById = data.Services.ToDictionary(s => s.Id);
            var employeesById = data.Employees.ToDictionary(e => e.Id);

            foreach (var check in data.Checks)
            {
                var key = Key(check.Id);
                var count = Count("checks", data.Checks.Count);
                if (_map.ContainsKey(("checks", key)))
                {
                    count.AlreadyImported++;
                    continue;
                }

                if (!_customers.TryGetValue(check.CustomerId, out var customer))
                {
                    Skip(count, "checks", key, $"Customer {check.CustomerId} was not imported.");
                    continue;
                }

                if (check.ServiceIds.Count == 0)
                {
                    Skip(count, "checks", key, "Receipt has no services (the old app could save a receipt without its lines).");
                    continue;
                }

                var local = LegacyRules.FixReceiptTime(check.RecordedAt);
                var date = DateOnly.FromDateTime(local);
                var prices = check.ServiceIds.Select(id => servicesById.TryGetValue(id, out var s) ? s.Price : 0m).ToList();
                var amounts = LegacyRules.ReceiptLineAmounts(check.Sum, prices, vat);
                var lines = check.ServiceIds.Select((id, i) =>
                {
                    var name = servicesById.TryGetValue(id, out var s) ? s.Name : $"Service #{id}";
                    var visit = LegacyRules.VisitForReceiptLine(data.Visits, check.CustomerId, id, date);
                    var staffName = visit is not null && employeesById.TryGetValue(visit.EmployeeId, out var e) ? $"{e.FirstName} {e.LastName}" : null;
                    return new LegacyLine(name, visit?.Date ?? date, staffName, amounts[i]);
                }).ToList();

                var listTotal = Money.Round(prices.Sum() * (100m + vat) / 100m);
                if (listTotal != Money.Round(check.Sum))
                {
                    Issue("checks", key, IssueKinds.Info,
                        $"Receipt total {check.Sum:0.00} differs from list prices + VAT ({listTotal:0.00}); lines were scaled to the receipt total.");
                }

                try
                {
                    var issuedAt = zone.ToInstant(date, TimeOnly.FromDateTime(local));
                    var invoice = Invoice.ImportLegacy(check.Id, customer, date, issuedAt, lines, Money.Round(check.Sum), vat, salon?.Currency ?? "ILS", clock);
                    db.Invoices.Add(invoice);
                    Map("checks", key, invoice.Id);
                    count.Imported++;
                }
                catch (DomainException e)
                {
                    Skip(count, "checks", key, e.Message);
                }
            }
        }

        private void Notes()
        {
            if (data.Company is { } company)
            {
                Issue("comp_info", "1", IssueKinds.Info,
                    $"Salon profile in the old app: {company.Name}, {company.Address}, {company.Phone}, {company.Email}, business ID {company.License}. Check Settings → Salon.");
            }

            foreach (var user in data.Users)
            {
                Issue("users", user.Login, IssueKinds.Info,
                    $"Login \"{user.Login}\" ({(user.IsBoss ? "owner" : "staff")}) is not migrated: old passwords are unsafe MD5. Invite the person from their staff profile.");
            }

            if (data.VatPercent is { } vat)
            {
                Issue("taxes_sales", "1", IssueKinds.Info, $"Old VAT rate {vat}% is used for imported receipts. New invoices use Settings → VAT rates.");
            }

            if (data.CityRows > 0)
            {
                Issue("city", "*", IssueKinds.Info, $"{data.CityRows} city names were a lookup list only and are not imported.");
            }
        }

        public async Task<ImportReport> ReportAsync(string source, bool dryRun, DateTimeOffset startedAt, CancellationToken ct)
        {
            var invoiceIds = _map.Where(m => m.Key.Source == "checks").Select(m => m.Value).ToList();
            var imported = await db.Invoices.AsNoTracking()
                .Where(i => invoiceIds.Contains(i.Id))
                .Select(i => new { i.IssueDate, i.Total })
                .ToListAsync(ct);

            string Month(DateOnly d) => d.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            var legacy = data.Checks.GroupBy(c => Month(DateOnly.FromDateTime(c.RecordedAt))).ToDictionary(g => g.Key, g => g.Sum(c => Money.Round(c.Sum)));
            var created = imported.GroupBy(i => Month(i.IssueDate!.Value)).ToDictionary(g => g.Key, g => g.Sum(i => i.Total));
            var revenue = legacy.Keys.Union(created.Keys).Order(StringComparer.Ordinal)
                .Select(m => new MonthRevenue(m, legacy.GetValueOrDefault(m), created.GetValueOrDefault(m)))
                .ToList();

            string[] order = ["services", "employees", "customers", "timetable", "checks"];
            var tables = order.Where(_counts.ContainsKey)
                .Select(t => _counts[t])
                .Select(c => new TableCount(c.Table, c.Legacy, c.Imported, c.Matched, c.AlreadyImported, c.Skipped))
                .ToList();

            return new ImportReport(Path.GetFileName(source), dryRun, startedAt, clock.GetUtcNow(), tables, revenue, [.. _issues]);
        }

        private async Task<T?> MappedAsync<T>(string source, string key, CancellationToken ct)
            where T : class
        {
            if (!_map.TryGetValue((source, key), out var id))
            {
                return null;
            }

            return await db.Set<T>().FindAsync([id], ct);
        }

        private void Link<T>(string source, string key, T entity, int legacyId, Dictionary<int, T> into)
            where T : Entity
        {
            into[legacyId] = entity;
            Map(source, key, entity.Id);
        }

        private void Map(string source, string key, Guid id)
        {
            _map[(source, key)] = id;
            db.LegacyImportMap.Add(new LegacyImportMapEntry { Source = source, LegacyKey = key, EntityId = id, ImportedAt = clock.GetUtcNow() });
        }

        private Counter Count(string table, int legacy)
        {
            if (!_counts.TryGetValue(table, out var counter))
            {
                _counts[table] = counter = new Counter(table, legacy);
            }

            return counter;
        }

        private void Skip(Counter count, string table, string key, string message)
        {
            count.Skipped++;
            Issue(table, key, IssueKinds.Skipped, message);
        }

        private void Issue(string table, string key, string kind, string message) => _issues.Add(new ImportIssue(table, key, kind, message));

        private static string Key(int id) => id.ToString(CultureInfo.InvariantCulture);

        private static string? Safe(Func<string?> normalize)
        {
            try
            {
                return normalize();
            }
            catch (DomainException)
            {
                return null; // an invalid phone/email is dropped; the record is still imported if it has another contact
            }
        }
    }

    private sealed class Counter(string table, int legacy)
    {
        public string Table { get; } = table;
        public int Legacy { get; } = legacy;
        public int Imported { get; set; }
        public int Matched { get; set; }
        public int AlreadyImported { get; set; }
        public int Skipped { get; set; }
    }
}
