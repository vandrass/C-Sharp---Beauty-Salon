using BeautySalon.Domain.Catalog;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BeautySalon.Infrastructure.Persistence.Configurations;

internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable("appointments", t =>
        {
            t.HasCheckConstraint("ck_appointments_range", "starts_at < ends_at");
            t.HasCheckConstraint("ck_appointments_price", "price >= 0");
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Version).IsRowVersion();

        builder.Property(a => a.ServiceName).HasMaxLength(Service.NameMaxLength).IsRequired();
        builder.Property(a => a.Price).HasPrecision(12, 2);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Notes).HasMaxLength(Appointment.NotesMaxLength);
        builder.Property(a => a.CancelReason).HasMaxLength(Appointment.CancelReasonMaxLength);

        builder.HasOne<Customer>().WithMany().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StaffMember>().WithMany().HasForeignKey(a => a.StaffMemberId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Service>().WithMany().HasForeignKey(a => a.ServiceId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.StaffMemberId, a.StartsAt });
        builder.HasIndex(a => new { a.CustomerId, a.StartsAt });
        builder.HasIndex(a => a.StartsAt);

        // Exclusion constraints (no overlapping active appointments per staff member / per customer)
        // are created in the migration with raw SQL; see AppointmentConstraints.
    }
}

/// <summary>Names shared by the migration SQL and the API's error mapping.</summary>
public static class AppointmentConstraints
{
    public const string StaffNoOverlap = "ex_appointments_staff_no_overlap";
    public const string CustomerNoOverlap = "ex_appointments_customer_no_overlap";
}
