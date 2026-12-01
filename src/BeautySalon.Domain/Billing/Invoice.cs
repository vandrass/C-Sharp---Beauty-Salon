using BeautySalon.Domain.Common;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Settings;

namespace BeautySalon.Domain.Billing;

/// <summary>
/// Tax invoice / receipt. Lines copy the service name and price from the appointment; VAT and totals are computed
/// here and frozen when the invoice is issued, so later price or tax changes never alter an issued document.
/// </summary>
public sealed class Invoice : Entity
{
    public const int VoidReasonMaxLength = 200;

    private readonly List<InvoiceLine> _lines = [];
    private readonly List<Payment> _payments = [];
    private readonly List<Refund> _refunds = [];

    private Invoice() { } // EF Core

    public InvoiceStatus Status { get; private set; }

    /// <summary>"2026-0007". Assigned on issue; gapless per year.</summary>
    public string? Number { get; private set; }
    public int? NumberYear { get; private set; }
    public int? NumberSequence { get; private set; }

    public Guid CustomerId { get; private set; }
    public string CustomerName { get; private set; } = string.Empty;
    public string? CustomerPhone { get; private set; }
    public string? CustomerEmail { get; private set; }

    public string Currency { get; private set; } = "ILS";
    public bool PricesIncludeTax { get; private set; }
    public decimal TaxPercent { get; private set; }

    public DiscountType DiscountType { get; private set; }
    public decimal DiscountValue { get; private set; }

    // Stored (not just computed) so reports can sum them in SQL.
    public decimal Subtotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal NetAmount { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal Total { get; private set; }
    public decimal PaidAmount { get; private set; }

    /// <summary>Money given back. A refund also credits the invoice, so revenue = Total − RefundedAmount.</summary>
    public decimal RefundedAmount { get; private set; }

    public DateOnly? IssueDate { get; private set; }
    public DateTimeOffset? IssuedAt { get; private set; }
    public DateTimeOffset? VoidedAt { get; private set; }
    public string? VoidReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Imported from the old desktop app (ADR 0010). Keeps its original number ("L-38") and total.</summary>
    public bool IsLegacy { get; private set; }

    public IReadOnlyList<InvoiceLine> Lines => _lines;
    public IReadOnlyList<Payment> Payments => _payments;
    public IReadOnlyList<Refund> Refunds => _refunds;

    /// <summary>What can still be refunded.</summary>
    public decimal RefundableAmount => PaidAmount - RefundedAmount;

    public decimal Balance => Total - PaidAmount;

    public PaymentStatus PaymentStatus =>
        RefundedAmount > 0 && RefundedAmount >= PaidAmount ? PaymentStatus.Refunded
        : PaidAmount <= 0 ? PaymentStatus.Unpaid
        : PaidAmount >= Total ? PaymentStatus.Paid
        : PaymentStatus.PartiallyPaid;

    /// <summary>Draft invoice for completed appointments of one customer.</summary>
    public static Invoice CreateDraft(
        Customer customer, IReadOnlyCollection<Appointment> appointments, SalonProfile salon, TaxRate taxRate, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(appointments);
        ArgumentNullException.ThrowIfNull(salon);
        ArgumentNullException.ThrowIfNull(taxRate);
        ArgumentNullException.ThrowIfNull(clock);

        if (appointments.Count == 0)
        {
            throw new DomainException("invoice.no_lines", "Choose at least one appointment to invoice.");
        }

        if (appointments.Any(a => a.CustomerId != customer.Id))
        {
            throw new DomainException("invoice.mixed_customers", "All appointments on one invoice must belong to the same customer.");
        }

        if (appointments.Any(a => a.Status != AppointmentStatus.Completed))
        {
            throw new DomainException("invoice.not_completed", "Only completed appointments can be invoiced.");
        }

        var now = clock.GetUtcNow();
        var invoice = new Invoice
        {
            Status = InvoiceStatus.Draft,
            CustomerId = customer.Id,
            Currency = salon.Currency,
            PricesIncludeTax = salon.PricesIncludeTax,
            TaxPercent = taxRate.Percent,
            CreatedAt = now,
        };
        invoice.CopyCustomer(customer);
        invoice._lines.AddRange(appointments.OrderBy(a => a.StartsAt).Select(InvoiceLine.FromAppointment));
        invoice.Recalculate(now);
        return invoice;
    }

    public const string LegacyNumberPrefix = "L-";

    /// <summary>
    /// A receipt from the old app, imported as an issued and fully paid invoice. The old app stored only the total
    /// (VAT included), so line amounts are supplied by the importer and must add up to it exactly. The legacy number
    /// keeps its own "L-" series, so the gapless numbering of new invoices is untouched.
    /// </summary>
    public static Invoice ImportLegacy(
        int legacyNumber, Customer customer, DateOnly issueDate, DateTimeOffset issuedAt, IReadOnlyList<LegacyLine> lines,
        decimal total, decimal taxPercent, string currency, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(legacyNumber);

        if (lines.Count == 0)
        {
            throw new DomainException("invoice.no_lines", "A legacy receipt needs at least one line.");
        }

        if (total < 0 || decimal.Round(total, 2) != total || lines.Sum(l => l.Amount) != total)
        {
            throw new DomainException("invoice.legacy_total_mismatch", "Legacy line amounts must add up to the receipt total.");
        }

        var invoice = new Invoice
        {
            Status = InvoiceStatus.Issued,
            IsLegacy = true,
            Number = $"{LegacyNumberPrefix}{legacyNumber}",
            CustomerId = customer.Id,
            Currency = currency,
            PricesIncludeTax = true,
            TaxPercent = taxPercent,
            IssueDate = issueDate,
            IssuedAt = issuedAt.ToUniversalTime(),
            CreatedAt = clock.GetUtcNow(),
        };
        invoice.CopyCustomer(customer);
        invoice._lines.AddRange(lines.Select(InvoiceLine.FromLegacy));
        invoice.Recalculate(clock.GetUtcNow());
        if (total > 0)
        {
            var payment = Payment.Create(PaymentMethod.Other, total, "Imported from the old app", new FixedInstant(invoice.IssuedAt.Value));
            invoice._payments.Add(payment);
            invoice.PaidAmount = total;
        }

        return invoice;
    }

    public void SetDiscount(DiscountType type, decimal value, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus("change the discount of", InvoiceStatus.Draft);

        switch (type)
        {
            case DiscountType.None:
                value = 0;
                break;
            case DiscountType.Percent when value is <= 0 or > 100:
                throw new DomainException("invoice.invalid_discount", "A percentage discount must be between 0 and 100.");
            case DiscountType.Amount when value <= 0 || value > Subtotal:
                throw new DomainException("invoice.invalid_discount", "The discount must be more than 0 and not more than the subtotal.");
        }

        if (decimal.Round(value, 2) != value)
        {
            throw new DomainException("invoice.invalid_discount", "Use at most two decimals.");
        }

        DiscountType = type;
        DiscountValue = value;
        Recalculate(clock.GetUtcNow());
    }

    /// <summary>Freezes the invoice: assigns its number and applies the VAT rate valid on the issue date.</summary>
    public void Issue(int year, int sequence, DateOnly issueDate, Customer customer, TaxRate taxRate, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(taxRate);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus("issue", InvoiceStatus.Draft);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sequence);

        var now = clock.GetUtcNow();
        CopyCustomer(customer); // latest contact details go on the document
        TaxPercent = taxRate.Percent;
        Recalculate(now);
        Status = InvoiceStatus.Issued;
        NumberYear = year;
        NumberSequence = sequence;
        Number = FormatNumber(year, sequence);
        IssueDate = issueDate;
        IssuedAt = now;
    }

    public Payment RecordPayment(PaymentMethod method, decimal amount, string? reference, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus("take a payment for", InvoiceStatus.Issued);

        if (amount <= 0 || decimal.Round(amount, 2) != amount)
        {
            throw new DomainException("payment.invalid_amount", "Enter an amount above 0 with at most two decimals.");
        }

        if (amount > Balance)
        {
            throw new DomainException("payment.overpaid", $"The amount is more than the balance ({Balance:0.00}).");
        }

        var payment = Payment.Create(method, amount, reference, clock);
        _payments.Add(payment);
        PaidAmount += amount;
        UpdatedAt = payment.PaidAt;
        return payment;
    }

    /// <summary>
    /// Gives money back (e.g. a complaint). The refund also credits the invoice by the same amount, so the balance
    /// is unchanged and revenue is <c>Total − RefundedAmount</c>.
    /// </summary>
    public Refund RecordRefund(PaymentMethod method, decimal amount, string reason, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus("refund", InvoiceStatus.Issued);

        if (amount <= 0 || decimal.Round(amount, 2) != amount)
        {
            throw new DomainException("refund.invalid_amount", "Enter an amount above 0 with at most two decimals.");
        }

        if (amount > RefundableAmount)
        {
            throw new DomainException("refund.too_much", $"Only {RefundableAmount:0.00} was paid and not yet refunded.");
        }

        var refund = Refund.Create(method, amount, reason, clock);
        _refunds.Add(refund);
        RefundedAmount += amount;
        UpdatedAt = refund.RefundedAt;
        return refund;
    }

    /// <summary>
    /// Cancels an issued invoice that holds no money (nothing paid, or everything refunded).
    /// Its number stays used (no gaps); appointments become billable again.
    /// </summary>
    /// <summary>
    /// Customer anonymization: removes the contact snapshot. The name stays because a tax invoice must show who it was
    /// issued to; drafts get the anonymized name too since they are not legal documents yet.
    /// </summary>
    public void EraseCustomerContact(string anonymizedName, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        CustomerPhone = null;
        CustomerEmail = null;
        if (Status == InvoiceStatus.Draft)
        {
            CustomerName = anonymizedName;
        }

        UpdatedAt = clock.GetUtcNow();
    }

    public void Void(string? reason, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus("void", InvoiceStatus.Issued);
        if (RefundableAmount > 0)
        {
            throw new DomainException("invoice.has_payments", "This invoice still holds payments. Refund them first.");
        }

        Status = InvoiceStatus.Void;
        VoidedAt = clock.GetUtcNow();
        VoidReason = Guard.OptionalText(reason, VoidReasonMaxLength, "invoice.void_reason", "Reason");
        UpdatedAt = VoidedAt.Value;
        foreach (var line in _lines)
        {
            line.Release();
        }
    }

    public void EnsureDeletable() => EnsureStatus("delete", InvoiceStatus.Draft);

    public void EnsureCanIssue() => EnsureStatus("issue", InvoiceStatus.Draft);

    public static string FormatNumber(int year, int sequence) => $"{year}-{sequence:0000}";

    private void CopyCustomer(Customer customer)
    {
        CustomerName = customer.FullName;
        CustomerPhone = customer.Phone;
        CustomerEmail = customer.Email;
    }

    private void Recalculate(DateTimeOffset now)
    {
        Subtotal = _lines.Sum(l => l.Amount);
        DiscountAmount = DiscountType switch
        {
            DiscountType.Percent => Money.Round(Subtotal * DiscountValue / 100m),
            DiscountType.Amount => Math.Min(DiscountValue, Subtotal),
            _ => 0m,
        };

        var afterDiscount = Subtotal - DiscountAmount;
        if (PricesIncludeTax)
        {
            Total = afterDiscount;
            TaxAmount = Money.Round(Total * TaxPercent / (100m + TaxPercent));
            NetAmount = Total - TaxAmount;
        }
        else
        {
            NetAmount = afterDiscount;
            TaxAmount = Money.Round(NetAmount * TaxPercent / 100m);
            Total = NetAmount + TaxAmount;
        }

        UpdatedAt = now;
    }

    private void EnsureStatus(string action, InvoiceStatus required)
    {
        if (Status != required)
        {
            throw new DomainException("invoice.invalid_status", $"Cannot {action} an invoice that is {Status.ToString().ToLowerInvariant()}.");
        }
    }
}

/// <summary>One billed appointment. Name and price are snapshots.</summary>
public sealed class InvoiceLine
{
    private InvoiceLine() { } // EF Core

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid? AppointmentId { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public DateOnly? ServiceDate { get; private set; }
    public string? StaffName { get; private set; }
    public int Quantity { get; private set; } = 1;
    public decimal UnitPrice { get; private set; }

    /// <summary>False once the invoice is voided, so the appointment can be invoiced again.</summary>
    public bool Active { get; private set; } = true;

    public decimal Amount => UnitPrice * Quantity;

    internal static InvoiceLine FromLegacy(LegacyLine line) => new()
    {
        Description = line.Description,
        ServiceDate = line.ServiceDate,
        StaffName = line.StaffName,
        UnitPrice = line.Amount,
    };

    internal static InvoiceLine FromAppointment(Appointment a) => new()
    {
        AppointmentId = a.Id,
        Description = a.ServiceName,
        UnitPrice = a.Price,
    };

    /// <summary>Adds display details (local date, staff) that the appointment itself doesn't hold.</summary>
    public void Describe(DateOnly serviceDate, string staffName)
    {
        ServiceDate = serviceDate;
        StaffName = staffName;
    }

    internal void Release() => Active = false;
}

/// <summary>Money given back to the customer.</summary>
public sealed class Refund
{
    public const int ReasonMaxLength = 200;

    private Refund() { } // EF Core

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public PaymentMethod Method { get; private set; }
    public decimal Amount { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTimeOffset RefundedAt { get; private set; }

    internal static Refund Create(PaymentMethod method, decimal amount, string reason, TimeProvider clock) => new()
    {
        Method = method,
        Amount = amount,
        Reason = Guard.RequiredText(reason, ReasonMaxLength, "refund.reason", "Reason"),
        RefundedAt = clock.GetUtcNow(),
    };
}

public sealed class Payment
{
    public const int ReferenceMaxLength = 100;

    private Payment() { } // EF Core

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public PaymentMethod Method { get; private set; }
    public decimal Amount { get; private set; }
    public string? Reference { get; private set; }
    public DateTimeOffset PaidAt { get; private set; }

    internal static Payment Create(PaymentMethod method, decimal amount, string? reference, TimeProvider clock) => new()
    {
        Method = method,
        Amount = amount,
        Reference = Guard.OptionalText(reference, ReferenceMaxLength, "payment.reference", "Reference"),
        PaidAt = clock.GetUtcNow(),
    };
}

/// <summary>A line of a legacy receipt: what was sold and its share of the receipt total (VAT included).</summary>
public sealed record LegacyLine(string Description, DateOnly? ServiceDate, string? StaffName, decimal Amount);

/// <summary>A clock stopped at one instant, for records that happened in the past (imports).</summary>
internal sealed class FixedInstant(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
