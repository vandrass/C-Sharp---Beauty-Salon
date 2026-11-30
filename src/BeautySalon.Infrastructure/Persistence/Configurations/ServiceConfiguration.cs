using BeautySalon.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BeautySalon.Infrastructure.Persistence.Configurations;

internal sealed class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> builder)
    {
        builder.ToTable("services", t =>
        {
            t.HasCheckConstraint("ck_services_price", "price >= 0");
            t.HasCheckConstraint("ck_services_duration", $"duration_minutes BETWEEN {Service.MinDurationMinutes} AND {Service.MaxDurationMinutes}");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Version).IsRowVersion(); // PostgreSQL xmin

        builder.Property(s => s.Name).HasMaxLength(Service.NameMaxLength).IsRequired();
        builder.Property(s => s.Description).HasMaxLength(Service.DescriptionMaxLength);
        builder.Property(s => s.Price).HasPrecision(12, 2);
        builder.Ignore(s => s.IsArchived);

        // Name must be unique among active services (case-insensitive); archived ones may repeat.
        builder.HasIndex(s => s.Name)
            .HasDatabaseName("ux_services_name_active")
            .IsUnique()
            .HasFilter("archived_at IS NULL")
            .UseCollation(AppDbContext.CaseInsensitiveCollation);
    }
}
