using BeautySalon.Domain.Scheduling;
using BeautySalon.Infrastructure.Email;
using BeautySalon.Infrastructure.Identity;
using BeautySalon.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BeautySalon.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = ConnectionStrings.Resolve(configuration);

        services.AddDbContext<AppDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure())
            .UseSnakeCaseNamingConvention());

        services
            .AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 10;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        // Keys live in the database so cookies and emailed tokens survive restarts and work across instances.
        services.AddDataProtection().SetApplicationName("BeautySalon").PersistKeysToDbContext<AppDbContext>();
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromDays(3));

        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.Configure<AppUrlOptions>(configuration.GetSection(AppUrlOptions.SectionName));
        services.AddScoped<IEmailOutbox, EmailOutbox>();
        services.AddScoped<IAttachmentRenderer, AttachmentRenderer>();
        services.AddScoped<IEmailTransport>(sp => sp.GetRequiredService<IOptions<EmailOptions>>().Value.Mode switch
        {
            EmailMode.Smtp => ActivatorUtilities.CreateInstance<SmtpEmailTransport>(sp),
            EmailMode.Pickup => ActivatorUtilities.CreateInstance<PickupDirectoryTransport>(sp),
            _ => new DisabledTransport(),
        });
        services.AddHostedService<OutboxProcessor>();

        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);

        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
        services.AddScoped<DbInitializer>();
        services.AddSingleton(TimeProvider.System);

        var salon = configuration.GetSection(SalonOptions.SectionName).Get<SalonOptions>() ?? new SalonOptions();
        services.AddSingleton(SalonTimeZone.FromId(salon.TimeZone));

        return services;
    }
}
