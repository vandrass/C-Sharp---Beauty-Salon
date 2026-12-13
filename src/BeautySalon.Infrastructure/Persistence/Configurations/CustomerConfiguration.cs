using BeautySalon.Domain.Common;
using BeautySalon.Domain.Customers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BeautySalon.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers", t =>
            t.HasCheckConstraint("ck_customers_contact", "phone IS NOT NULL OR email IS NOT NULL OR anonymized_at IS NOT NULL"));

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Version).IsRowVersion();

        builder.Property(c => c.FirstName).HasMaxLength(Customer.NameMaxLength).IsRequired();
        builder.Property(c => c.LastName).HasMaxLength(Customer.NameMaxLength).IsRequired();
        builder.Property(c => c.Phone).HasMaxLength(16);
        builder.Property(c => c.Email).HasMaxLength(254);
        builder.Property(c => c.Notes).HasMaxLength(Customer.NotesMaxLength);
        builder.Property(c => c.PreferredLanguage).HasMaxLength(Languages.MaxLength);
        builder.Ignore(c => c.IsArchived);
        builder.Ignore(c => c.FullName);

        builder.HasIndex(c => c.Phone);
        builder.HasIndex(c => c.Email);
        builder.HasIndex(c => new { c.LastName, c.FirstName });
    }
}
