using BeautySalon.Infrastructure;
using BeautySalon.Infrastructure.LegacyImport;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// Imports the old WinForms app's data from a MySQL/MariaDB dump (ADR 0010, docs/go-live.md).
//
//   dotnet run --project src/BeautySalon.LegacyImport -- <dump.sql> [--dry-run] [--report <file.md>]
//
// Database: DATABASE_URL or ConnectionStrings__Default (environment), or the API's user secrets in development.
// Time zone: Salon__TimeZone (default Asia/Jerusalem), the same setting as the API.
const string Usage = "Usage: BeautySalon.LegacyImport <dump.sql> [--dry-run] [--report <file.md>]";

var dumpPath = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
var dryRun = args.Contains("--dry-run");
var reportIndex = Array.IndexOf(args, "--report");
var reportPath = reportIndex >= 0 && reportIndex + 1 < args.Length ? args[reportIndex + 1] : null;
if (dumpPath is null || dumpPath == reportPath)
{
    Console.Error.WriteLine(Usage);
    return 2;
}

if (!File.Exists(dumpPath))
{
    Console.Error.WriteLine($"File not found: {dumpPath}");
    return 2;
}

var configuration = new ConfigurationBuilder()
    .AddUserSecrets(typeof(Program).Assembly, optional: true)
    .AddEnvironmentVariables()
    .Build();

var services = new ServiceCollection()
    .AddLogging(b => b.AddSimpleConsole().SetMinimumLevel(LogLevel.Warning).AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Error))
    .AddInfrastructure(configuration);
services.AddScoped<LegacyImporter>();

await using var provider = services.BuildServiceProvider();
await using var scope = provider.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
if (pending.Count > 0)
{
    Console.Error.WriteLine($"The database is missing {pending.Count} migration(s). Start the app once (it migrates on startup) and try again.");
    return 1;
}

Console.WriteLine($"Reading {dumpPath} …");
var data = LegacyData.FromDump(SqlDump.Parse(await File.ReadAllTextAsync(dumpPath)));
Console.WriteLine(
    $"Found {data.Customers.Count} customers, {data.Employees.Count} employees, {data.Services.Count} services, " +
    $"{data.Visits.Count} appointments, {data.Checks.Count} receipts.");

var report = await scope.ServiceProvider.GetRequiredService<LegacyImporter>().ImportAsync(data, dumpPath, dryRun);
var markdown = report.ToMarkdown();
if (reportPath is not null)
{
    await File.WriteAllTextAsync(reportPath, markdown);
    Console.WriteLine($"Report written to {reportPath}");
}
else
{
    Console.WriteLine(markdown);
}

Console.WriteLine(dryRun ? "Dry run: nothing was saved." : "Import saved.");
return report.Balanced ? 0 : 3; // non-zero so scripts notice a report that needs review
