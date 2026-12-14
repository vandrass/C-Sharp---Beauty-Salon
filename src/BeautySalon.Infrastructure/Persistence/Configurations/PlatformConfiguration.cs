using BeautySalon.Domain.Common;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Settings;
using BeautySalon.Domain.Staff;
using BeautySalon.Infrastructure.Email;
using BeautySalon.Infrastructure.Identity;
using BeautySalon.Infrastructure.LegacyImport;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BeautySalon.Infrastructure.Persistence.Configurations;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Type).HasMaxLength(50).IsRequired();
        builder.Property(m => m.Payload).HasColumnType("jsonb").IsRequired();
        builder.Property(m => m.LastError).HasMaxLength(1000);
        // The processor only looks at pending messages.
        builder.HasIndex(m => m.NextAttemptAt).HasFilter("sent_at IS NULL AND failed_at IS NULL");
    }
}

internal sealed class DataProtectionKeyConfiguration : IEntityTypeConfiguration<DataProtectionKey>
{
    public void Configure(EntityTypeBuilder<DataProtectionKey> builder) => builder.ToTable("data_protection_keys");
}

internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.Property(u => u.DisplayName).HasMaxLength(101);
        builder.Property(u => u.Language).HasMaxLength(Languages.MaxLength);
        builder.HasOne<StaffMember>().WithMany().HasForeignKey(u => u.StaffMemberId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(u => u.StaffMemberId).IsUnique().HasFilter("staff_member_id IS NOT NULL");
        builder.HasOne<Customer>().WithMany().HasForeignKey(u => u.CustomerId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(u => u.CustomerId).IsUnique().HasFilter("customer_id IS NOT NULL");
    }
}

internal sealed class LegacyImportMapConfiguration : IEntityTypeConfiguration<LegacyImportMapEntry>
{
    public void Configure(EntityTypeBuilder<LegacyImportMapEntry> builder)
    {
        builder.ToTable("legacy_import_map");
        builder.HasKey(m => new { m.Source, m.LegacyKey });
        builder.Property(m => m.Source).HasMaxLength(30);
        builder.Property(m => m.LegacyKey).HasMaxLength(100);
    }
}

internal sealed class LegacyImportRunConfiguration : IEntityTypeConfiguration<LegacyImportRun>
{
    public void Configure(EntityTypeBuilder<LegacyImportRun> builder)
    {
        builder.ToTable("legacy_import_runs");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.SourceFile).HasMaxLength(260);
        builder.Property(r => r.Report).HasColumnType("jsonb").IsRequired();
    }
}

internal sealed class OnlineBookingPolicyConfiguration : IEntityTypeConfiguration<OnlineBookingPolicy>
{
    public void Configure(EntityTypeBuilder<OnlineBookingPolicy> builder)
    {
        builder.ToTable("online_booking_policy");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Version).IsRowVersion();
    }
}
