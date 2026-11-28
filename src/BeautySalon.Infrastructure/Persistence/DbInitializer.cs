using BeautySalon.Domain.Catalog;
using BeautySalon.Domain.Identity;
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
