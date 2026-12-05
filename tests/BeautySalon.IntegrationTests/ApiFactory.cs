using System.Net.Http.Json;
using BeautySalon.Domain.Identity;
using BeautySalon.Infrastructure.Email;
using BeautySalon.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(BeautySalon.IntegrationTests.ApiFactory))]

namespace BeautySalon.IntegrationTests;

/// <summary>
/// Boots the real API against a real PostgreSQL database.
/// - CI / machines with Docker: a throwaway Testcontainers PostgreSQL.
/// - Otherwise: set TEST_DATABASE_URL to a server connection string; a unique database is created per run.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string OwnerEmail = "owner@test.local";
    public const string ReceptionistEmail = "desk@test.local";
    public const string Password = "Test-Password-123";

    private PostgreSqlContainer? _container;
    private string _connectionString = string.Empty;
    private string? _createdDatabase;
    private string? _adminConnectionString;

    /// <summary>Logged-in clients, created once (login is rate limited).</summary>
    public HttpClient Owner { get; private set; } = null!;
    public HttpClient Receptionist { get; private set; } = null!;

    /// <summary>Every email the app sends during the test run.</summary>
    public CapturingEmailTransport Emails { get; } = new();

    public async ValueTask InitializeAsync()
    {
        var external = Environment.GetEnvironmentVariable("TEST_DATABASE_URL");
        if (string.IsNullOrWhiteSpace(external))
        {
            _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await _container.StartAsync();
            _connectionString = _container.GetConnectionString();
        }
        else
        {
            _adminConnectionString = external;
            _createdDatabase = $"salon_test_{Guid.NewGuid():N}";
            await using (var conn = new NpgsqlConnection(external))
            {
                await conn.OpenAsync();
                await using var cmd = new NpgsqlCommand($"CREATE DATABASE \"{_createdDatabase}\"", conn);
                await cmd.ExecuteNonQueryAsync();
            }

            _connectionString = new NpgsqlConnectionStringBuilder(external) { Database = _createdDatabase }.ConnectionString;
        }

        Owner = await LoginAsync(OwnerEmail);
        await CreateUserAsync(ReceptionistEmail, Roles.Receptionist);
        Receptionist = await LoginAsync(ReceptionistEmail);
    }

    public HttpClient CreateAnonymousClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _connectionString);
        builder.UseSetting("Seed:MigrateOnStartup", "true");
        builder.UseSetting("Seed:DemoData", "false");
        builder.UseSetting("Seed:OwnerEmail", OwnerEmail);
        builder.UseSetting("Seed:OwnerPassword", Password);
        builder.UseSetting("RateLimiting:LoginPermitLimit", "1000");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "Error");
        builder.UseSetting("Email:Mode", "Smtp"); // replaced below; must not be Disabled
        builder.UseSetting("Email:PollInterval", "00:00:00.200");
        builder.UseSetting("App:PublicUrl", "https://salon.test");
        builder.UseSetting("Reminders:Enabled", "false"); // tests run reminders directly, at a chosen time
        builder.ConfigureTestServices(services => services.AddSingleton<IEmailTransport>(Emails));
    }

    /// <param name="role">Null creates an account without any staff role (like a future client-portal customer).</param>
    public async Task CreateUserAsync(string email, string? role, Guid? staffMemberId = null)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = role ?? "No role", StaffMemberId = staffMemberId };
        (await users.CreateAsync(user, Password)).Succeeded.ShouldBeTrue();
        if (role is not null)
        {
            await users.AddToRoleAsync(user, role);
        }
    }

    public async Task<HttpClient> LoginAsync(string email, string password = Password)
    {
        var client = CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        return client;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
        else if (_createdDatabase is not null)
        {
            NpgsqlConnection.ClearAllPools();
            await using var conn = new NpgsqlConnection(_adminConnectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_createdDatabase}\" WITH (FORCE)", conn);
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
