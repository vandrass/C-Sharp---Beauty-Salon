using BeautySalon.Infrastructure.LegacyImport;

namespace BeautySalon.IntegrationTests;

/// <summary>Parser and mapping rules (no database).</summary>
public class LegacyDumpTests
{
    [Fact]
    public void Parses_inserts_with_escapes_nulls_numbers_and_ignores_other_sql()
    {
        const string sql = """
            -- phpMyAdmin SQL Dump
            /*!40101 SET NAMES utf8mb4 */;
            CREATE TABLE `city` (`city_id` int, `city_name` varchar(50));
            INSERT INTO `city` (`city_id`, `city_name`) VALUES
            (15, 'NO\'AM   '),
            (16, 'It''s; tricky'), (17, NULL);
            # a comment with INSERT INTO `nope`
            INSERT INTO city (city_id, city_name) VALUES (18, "Back\\slash\nnew");
            ALTER TABLE `city` ADD PRIMARY KEY (`city_id`);
            """;

        var city = SqlDump.Parse(sql)["city"];

        city.Columns.ShouldBe(["city_id", "city_name"]);
        city.Rows.Count.ShouldBe(4);
        city.Rows[0].ShouldBe([15m, "NO'AM   "]);
        city.Rows[1][1].ShouldBe("It's; tricky");
        city.Rows[2][1].ShouldBeNull();
        city.Rows[3][1].ShouldBe("Back\\slash\nnew");
    }

    [Fact]
    public void Broken_dump_reports_the_line()
    {
        Should.Throw<FormatException>(() => SqlDump.Parse("\n\nINSERT INTO `t` (`a`) VALUES ('unterminated);"))
            .Message.ShouldContain("line 3");
    }

    [Fact]
    public void Receipt_times_lose_the_month_that_was_stored_as_minutes()
    {
        LegacyRules.FixReceiptTime(new DateTime(2021, 8, 16, 20, 8, 0)).ShouldBe(new DateTime(2021, 8, 16, 20, 0, 0));
    }

    [Theory]
    [InlineData(22, 25)]
    [InlineData(60, 60)]
    [InlineData(0, 5)]
    [InlineData(5000, 600)]
    public void Durations_become_five_minute_steps(int legacy, int expected) => LegacyRules.Duration(legacy).ShouldBe(expected);

    [Fact]
    public void Address_becomes_a_note()
    {
        LegacyRules.AddressNote("Zvika", 123, 3, "Tirat HaCarmel").ShouldBe("Address (from the old app): Zvika 123/3, Tirat HaCarmel");
        LegacyRules.AddressNote("", 0, 0, "").ShouldBeNull();
    }

    [Fact]
    public void Receipt_lines_are_list_prices_plus_vat_scaled_to_the_stored_total()
    {
        // Make Up 100 + Hair Styling 150 + Manicure 100 = 350 × 1.17 = 409.50 (legacy check 38).
        LegacyRules.ReceiptLineAmounts(409.5m, [100m, 150m, 100m], 17m).ShouldBe([117m, 175.5m, 117m]);

        // A total that doesn't match the prices is still kept exactly.
        LegacyRules.ReceiptLineAmounts(100m, [100m, 100m, 100m], 17m).Sum().ShouldBe(100m);
    }

    [Fact]
    public void Receipt_lines_find_the_nearest_visit_of_the_same_customer_and_service()
    {
        LegacyVisit Visit(string date, int customer, int service, int employee) =>
            new(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), new TimeOnly(9, 0), new TimeOnly(10, 0), employee, customer, service);
        LegacyVisit[] visits = [Visit("2021-08-17", 12, 21, 1), Visit("2021-08-23", 12, 21, 3), Visit("2021-08-17", 99, 21, 2)];

        LegacyRules.VisitForReceiptLine(visits, 12, 21, new DateOnly(2021, 8, 16))!.EmployeeId.ShouldBe(1); // paid the day before
        LegacyRules.VisitForReceiptLine(visits, 12, 21, new DateOnly(2021, 8, 22))!.EmployeeId.ShouldBe(3);
        LegacyRules.VisitForReceiptLine(visits, 12, 21, new DateOnly(2021, 9, 30)).ShouldBeNull(); // too far apart
        LegacyRules.VisitForReceiptLine(visits, 12, 24, new DateOnly(2021, 8, 16)).ShouldBeNull();
    }

    [Fact]
    public void The_real_legacy_dump_parses()
    {
        var data = LegacyData.FromDump(SqlDump.Parse(File.ReadAllText(LegacyDump.Path)));

        data.Customers.Count.ShouldBe(13);
        data.Employees.Count.ShouldBe(5);
        data.Services.Count.ShouldBe(17);
        data.Visits.Count.ShouldBe(32);
        data.Checks.Count.ShouldBe(14);
        data.Checks.Single(c => c.Id == 38).ServiceIds.ShouldBe([21, 24, 31]);
        data.VatPercent.ShouldBe(17m);
        data.Users.Select(u => u.Login).ShouldBe(["admin", "secretary"]);
    }
}

internal static class LegacyDump
{
    /// <summary>legacy/database/nails.sql, found by walking up from the test binaries to the repository root.</summary>
    public static string Path { get; } = Find();

    private static string Find()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = System.IO.Path.Combine(dir.FullName, "legacy", "database", "nails.sql");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("legacy/database/nails.sql not found above " + AppContext.BaseDirectory);
    }
}
