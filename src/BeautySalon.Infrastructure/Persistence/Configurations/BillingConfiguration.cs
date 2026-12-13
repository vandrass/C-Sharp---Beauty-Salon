using BeautySalon.Domain.Billing;
using BeautySalon.Domain.Common;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BeautySalon.Infrastructure.Persistence.Configurations;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoices", t =>
        {
            t.HasCheckConstraint("ck_invoices_amounts", "total >= 0 AND paid_amount >= 0 AND paid_amount <= total");
            t.HasCheckConstraint("ck_invoices_refunds", "refunded_amount >= 0 AND refunded_amount <= paid_amount");
            t.HasCheckConstraint("ck_invoices_number", "(status = 'Draft') = (number IS NULL)");
        });
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.Version).IsRowVersion();

        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(10);
        builder.Property(i => i.DiscountType).HasConversion<string>().HasMaxLength(10);
        builder.Property(i => i.Number).HasMaxLength(20);
        builder.HasIndex(i => i.Number).IsUnique();
        builder.HasIndex(i => new { i.NumberYear, i.NumberSequence }).IsUnique();
        builder.HasIndex(i => i.CustomerId);
        builder.HasIndex(i => i.IssueDate);

        builder.Property(i => i.CustomerName).HasMaxLength(101).IsRequired();
        builder.Property(i => i.CustomerPhone).HasMaxLength(16);
        builder.Property(i => i.CustomerEmail).HasMaxLength(254);
        builder.Property(i => i.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(i => i.VoidReason).HasMaxLength(Invoice.VoidReasonMaxLength);
        foreach (var money in new[] { nameof(Invoice.Subtotal), nameof(Invoice.DiscountAmount), nameof(Invoice.NetAmount), nameof(Invoice.TaxAmount), nameof(Invoice.Total), nameof(Invoice.PaidAmount), nameof(Invoice.RefundedAmount), nameof(Invoice.DiscountValue), nameof(Invoice.TaxPercent) })
        {
            builder.Property(money).HasPrecision(12, 2);
        }

        builder.Ignore(i => i.Balance);
        builder.Ignore(i => i.PaymentStatus);
        builder.Ignore(i => i.RefundableAmount);
        builder.HasOne<Customer>().WithMany().HasForeignKey(i => i.CustomerId).OnDelete(DeleteBehavior.Restrict);

        builder.OwnsMany(i => i.Lines, line =>
        {
            line.ToTable("invoice_lines");
            line.WithOwner().HasForeignKey("invoice_id");
            line.HasKey(l => l.Id);
            line.Property(l => l.Id).ValueGeneratedNever();
            line.Property(l => l.Description).HasMaxLength(100).IsRequired();
            line.Property(l => l.StaffName).HasMaxLength(101);
            line.Property(l => l.UnitPrice).HasPrecision(12, 2);
            line.Ignore(l => l.Amount);
            // An appointment can be on at most one active (draft or issued) invoice. Race-free.
            line.HasIndex(l => l.AppointmentId)
                .IsUnique()
                .HasFilter("active AND appointment_id IS NOT NULL")
                .HasDatabaseName(BillingConstraints.AppointmentInvoicedOnce);
        });
        builder.Navigation(i => i.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(i => i.Payments, payment =>
        {
            payment.ToTable("invoice_payments", t => t.HasCheckConstraint("ck_invoice_payments_amount", "amount > 0"));
            payment.WithOwner().HasForeignKey("invoice_id");
            payment.HasKey(p => p.Id);
            payment.Property(p => p.Id).ValueGeneratedNever();
            payment.Property(p => p.Method).HasConversion<string>().HasMaxLength(20);
            payment.Property(p => p.Amount).HasPrecision(12, 2);
            payment.Property(p => p.Reference).HasMaxLength(Payment.ReferenceMaxLength);
        });
        builder.Navigation(i => i.Payments).HasField("_payments").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(i => i.Refunds, refund =>
        {
            refund.ToTable("invoice_refunds", t => t.HasCheckConstraint("ck_invoice_refunds_amount", "amount > 0"));
            refund.WithOwner().HasForeignKey("invoice_id");
            refund.HasKey(r => r.Id);
            refund.Property(r => r.Id).ValueGeneratedNever();
            refund.Property(r => r.Method).HasConversion<string>().HasMaxLength(20);
            refund.Property(r => r.Amount).HasPrecision(12, 2);
            refund.Property(r => r.Reason).HasMaxLength(Refund.ReasonMaxLength).IsRequired();
        });
        builder.Navigation(i => i.Refunds).HasField("_refunds").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class InvoiceCounterConfiguration : IEntityTypeConfiguration<InvoiceCounter>
{
    public void Configure(EntityTypeBuilder<InvoiceCounter> builder)
    {
        builder.ToTable("invoice_counters");
        builder.HasKey(c => c.Year);
        builder.Property(c => c.Year).ValueGeneratedNever();
    }
}

internal sealed class SalonProfileConfiguration : IEntityTypeConfiguration<SalonProfile>
{
    public void Configure(EntityTypeBuilder<SalonProfile> builder)
    {
        builder.ToTable("salon_profile");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Version).IsRowVersion();
        builder.Property(s => s.Name).HasMaxLength(SalonProfile.NameMaxLength).IsRequired();
        builder.Property(s => s.Address).HasMaxLength(SalonProfile.AddressMaxLength);
        builder.Property(s => s.Phone).HasMaxLength(16);
        builder.Property(s => s.Email).HasMaxLength(254);
        builder.Property(s => s.BusinessId).HasMaxLength(SalonProfile.BusinessIdMaxLength);
        builder.Property(s => s.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(s => s.ReceiptFooter).HasMaxLength(SalonProfile.FooterMaxLength);
        builder.Property(s => s.Language).HasMaxLength(Languages.MaxLength).HasDefaultValue(Languages.Default);
    }
}

internal sealed class TaxRateConfiguration : IEntityTypeConfiguration<TaxRate>
{
    public void Configure(EntityTypeBuilder<TaxRate> builder)
    {
        builder.ToTable("tax_rates", t => t.HasCheckConstraint("ck_tax_rates_percent", "percent >= 0 AND percent <= 50"));
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Version).IsRowVersion();
        builder.Property(t => t.Percent).HasPrecision(5, 2);
        builder.HasIndex(t => t.ValidFrom).IsUnique();
    }
}

/// <summary>Last issued invoice number per year (gapless numbering).</summary>
public sealed class InvoiceCounter
{
    public int Year { get; set; }
    public int LastNumber { get; set; }
}

public static class BillingConstraints
{
    public const string AppointmentInvoicedOnce = "ux_invoice_lines_appointment_active";
}
