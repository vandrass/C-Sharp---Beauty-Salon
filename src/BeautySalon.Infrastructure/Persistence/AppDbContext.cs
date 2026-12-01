using BeautySalon.Domain.Billing;
using BeautySalon.Domain.Catalog;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Settings;
using BeautySalon.Domain.Staff;
using BeautySalon.Infrastructure.Email;
using BeautySalon.Infrastructure.Identity;
using BeautySalon.Infrastructure.LegacyImport;
using BeautySalon.Infrastructure.Persistence.Configurations;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BeautySalon.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    public const string CaseInsensitiveCollation = "case_insensitive";

    public DbSet<Service> Services => Set<Service>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();
    public DbSet<TimeOff> TimeOff => Set<TimeOff>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceCounter> InvoiceCounters => Set<InvoiceCounter>();
    public DbSet<SalonProfile> SalonProfiles => Set<SalonProfile>();
    public DbSet<TaxRate> TaxRates => Set<TaxRate>();
    public DbSet<OnlineBookingPolicy> OnlineBookingPolicies => Set<OnlineBookingPolicy>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<LegacyImportMapEntry> LegacyImportMap => Set<LegacyImportMapEntry>();
    public DbSet<LegacyImportRun> LegacyImportRuns => Set<LegacyImportRun>();

    /// <summary>ASP.NET Core data-protection keys (auth cookies, invitation/reset tokens) shared by all instances and restarts.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Case-insensitive ICU collation, used by unique indexes (e.g. service names).
        // btree_gist lets an exclusion constraint combine "=" on ids with "&&" on time ranges.
        builder.HasPostgresExtension("btree_gist");
        builder.HasCollation(CaseInsensitiveCollation, locale: "und-u-ks-level2", provider: "icu", deterministic: false);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
