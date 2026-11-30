using BeautySalon.Domain.Catalog;
using BeautySalon.Domain.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BeautySalon.Infrastructure.Persistence.Configurations;

internal sealed class StaffMemberConfiguration : IEntityTypeConfiguration<StaffMember>
{
    public void Configure(EntityTypeBuilder<StaffMember> builder)
    {
        builder.ToTable("staff_members");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Version).IsRowVersion();

        builder.Property(s => s.FirstName).HasMaxLength(StaffMember.NameMaxLength).IsRequired();
        builder.Property(s => s.LastName).HasMaxLength(StaffMember.NameMaxLength).IsRequired();
        builder.Property(s => s.JobTitle).HasMaxLength(StaffMember.JobTitleMaxLength);
        builder.Property(s => s.Phone).HasMaxLength(16);
        builder.Property(s => s.Email).HasMaxLength(254);
        builder.Property(s => s.CalendarColor).HasMaxLength(7).IsFixedLength().IsRequired();
        builder.Ignore(s => s.IsArchived);
        builder.Ignore(s => s.FullName);
        builder.Ignore(s => s.WeeklyMinutes);

        builder.OwnsMany(s => s.WorkingHours, hours =>
        {
            hours.ToTable("staff_working_hours", t => t.HasCheckConstraint("ck_staff_working_hours_range", "start_time < end_time"));
            hours.WithOwner().HasForeignKey("staff_member_id");
            hours.Property<int>("id").UseIdentityAlwaysColumn();
            hours.HasKey("id");
            hours.Property(p => p.Day).HasColumnName("day_of_week").HasConversion<int>();
            hours.Property(p => p.Start).HasColumnName("start_time");
            hours.Property(p => p.End).HasColumnName("end_time");
            hours.Ignore(p => p.Minutes);
        });
        builder.Navigation(s => s.WorkingHours).HasField("_workingHours").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(s => s.Services, services =>
        {
            services.ToTable("staff_services");
            services.WithOwner().HasForeignKey("staff_member_id");
            services.HasKey("staff_member_id", nameof(StaffService.ServiceId));
            // Cross-module reference by id; the FK keeps the database consistent.
            services.HasOne<Service>().WithMany().HasForeignKey(s => s.ServiceId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Navigation(s => s.Services).HasField("_services").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
