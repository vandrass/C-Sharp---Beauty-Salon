using System.Globalization;

namespace BeautySalon.Infrastructure.LegacyImport;

public sealed record LegacyCustomer(
    int Id, string FirstName, string LastName, DateOnly? BirthDate, string City, string Street, int House, int Apartment,
    string Phone, string Email, bool Deleted);

/// <remarks>The legacy salary column is deliberately not read: the new app has no place for it (ADR 0010).</remarks>
public sealed record LegacyEmployee(int Id, string FirstName, string LastName, string Phone, string Email, bool Deleted);

public sealed record LegacyService(int Id, string Name, int Minutes, decimal Price, bool Deleted);

public sealed record LegacyVisit(DateOnly Date, TimeOnly Start, TimeOnly End, int EmployeeId, int CustomerId, int ServiceId)
{
    /// <summary>The old table had no id; its primary key was all five columns.</summary>
    public string Key => string.Create(CultureInfo.InvariantCulture, $"{Date:yyyy-MM-dd}|{Start:HH\\:mm}|{EmployeeId}|{CustomerId}|{ServiceId}");
}

public sealed record LegacyCheck(int Id, int CustomerId, DateTime RecordedAt, decimal Sum, IReadOnlyList<int> ServiceIds);

public sealed record LegacyCompany(string Name, string Email, string Phone, string Address, string License);

public sealed record LegacyUser(string Login, bool IsBoss);

/// <summary>Typed view of the legacy <c>nails</c> database (see legacy/database/nails.sql).</summary>
public sealed record LegacyData(
    IReadOnlyList<LegacyCustomer> Customers,
    IReadOnlyList<LegacyEmployee> Employees,
    IReadOnlyList<LegacyService> Services,
    IReadOnlyList<LegacyVisit> Visits,
    IReadOnlyList<LegacyCheck> Checks,
    LegacyCompany? Company,
    IReadOnlyList<LegacyUser> Users,
    decimal? VatPercent,
    int CityRows)
{
    public static LegacyData FromDump(IReadOnlyDictionary<string, DumpTable> dump)
    {
        ArgumentNullException.ThrowIfNull(dump);
        IEnumerable<Row> Rows(string table) =>
            dump.TryGetValue(table, out var t) ? t.Rows.Select(r => new Row(t, r)) : [];

        var checkServices = Rows("check_service")
            .GroupBy(r => r.Int("check_id"))
            .ToDictionary(g => g.Key, g => (IReadOnlyList<int>)[.. g.Select(r => r.Int("service_id"))]);

        return new LegacyData(
            [.. Rows("customers").Select(r => new LegacyCustomer(
                r.Int("customer_id"), r.Text("first_name"), r.Text("last_name"), r.Date("birth_date"), r.Text("city"),
                r.Text("street"), r.Int("house"), r.Int("appartment"), r.Text("phone"), r.Text("mail"), r.Bool("deleted")))],
            [.. Rows("employees").Select(r => new LegacyEmployee(
                r.Int("employee_id"), r.Text("first_name"), r.Text("last_name"), r.Text("phone"), r.Text("mail"), r.Bool("deleted")))],
            [.. Rows("services").Select(r => new LegacyService(
                r.Int("service_id"), r.Text("name_service"), r.Int("executing_time"), r.Number("price"), r.Bool("deleted")))],
            [.. Rows("timetable").Select(r => new LegacyVisit(
                r.Date("date") ?? throw new FormatException("timetable row without a date"), r.Time("start_time"), r.Time("end_time"),
                r.Int("employee_id"), r.Int("customer_id"), r.Int("service_id")))],
            [.. Rows("checks").Select(r => new LegacyCheck(
                r.Int("check_id"), r.Int("customer_id"), r.DateTime("date_time"), r.Number("sum"),
                checkServices.GetValueOrDefault(r.Int("check_id")) ?? []))],
            Rows("comp_info").Select(r => new LegacyCompany(
                r.Text("comp_name"), r.Text("comp_email"), r.Text("comp_phone"), r.Text("comp_address"), r.Text("comp_license"))).FirstOrDefault(),
            [.. Rows("users").Select(r => new LegacyUser(r.Text("login"), r.Bool("if_boss")))],
            Rows("taxes_sales").Select(r => (decimal?)r.Number("vat")).FirstOrDefault(),
            dump.TryGetValue("city", out var city) ? city.Rows.Count : 0);
    }

    private readonly struct Row(DumpTable table, object?[] values)
    {
        private object? Value(string column) => values[table.Index(column)];

        public string Text(string column) => Convert.ToString(Value(column), CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;

        public int Int(string column) => Value(column) is decimal d ? (int)d : int.Parse(Text(column), CultureInfo.InvariantCulture);

        public decimal Number(string column) => Value(column) is decimal d ? d : decimal.Parse(Text(column), CultureInfo.InvariantCulture);

        public bool Bool(string column) => Int(column) != 0;

        /// <summary>MySQL "zero dates" (0000-00-00) and empty values become null.</summary>
        public DateOnly? Date(string column) =>
            DateOnly.TryParseExact(Text(column), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && d.Year > 1 ? d : null;

        public TimeOnly Time(string column) => TimeOnly.ParseExact(Text(column), ["HH:mm:ss", "HH:mm"], CultureInfo.InvariantCulture);

        public DateTime DateTime(string column) =>
            System.DateTime.ParseExact(Text(column), ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None);
    }
}
