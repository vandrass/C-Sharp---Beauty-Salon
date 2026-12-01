using System.ComponentModel.DataAnnotations;
using BeautySalon.Domain.Billing;

namespace BeautySalon.Api.Features.Billing;

public sealed record InvoiceSummaryResponse(
    Guid Id, string? Number, InvoiceStatus Status, PaymentStatus PaymentStatus, Guid CustomerId, string CustomerName,
    DateOnly? IssueDate, decimal Total, decimal PaidAmount, decimal Balance, string Currency, DateTimeOffset CreatedAt,
    bool IsLegacy = false)
{
    public static InvoiceSummaryResponse From(Invoice i) => new(
        i.Id, i.Number, i.Status, i.PaymentStatus, i.CustomerId, i.CustomerName, i.IssueDate, i.Total, i.PaidAmount,
        i.Balance, i.Currency, i.CreatedAt, i.IsLegacy);
}

public sealed record InvoiceLineResponse(
    Guid Id, Guid? AppointmentId, string Description, DateOnly? ServiceDate, string? StaffName, int Quantity, decimal UnitPrice, decimal Amount);

public sealed record PaymentResponse(Guid Id, PaymentMethod Method, decimal Amount, string? Reference, DateTimeOffset PaidAt);

public sealed record RefundResponse(Guid Id, PaymentMethod Method, decimal Amount, string Reason, DateTimeOffset RefundedAt);

public sealed record InvoiceResponse(
    Guid Id, string? Number, InvoiceStatus Status, PaymentStatus PaymentStatus,
    Guid CustomerId, string CustomerName, string? CustomerPhone, string? CustomerEmail,
    string Currency, bool PricesIncludeTax, decimal TaxPercent,
    DiscountType DiscountType, decimal DiscountValue,
    decimal Subtotal, decimal DiscountAmount, decimal NetAmount, decimal TaxAmount, decimal Total, decimal PaidAmount, decimal Balance,
    decimal RefundedAmount, decimal RefundableAmount,
    DateOnly? IssueDate, DateTimeOffset? IssuedAt, string? VoidReason,
    IReadOnlyList<InvoiceLineResponse> Lines, IReadOnlyList<PaymentResponse> Payments, IReadOnlyList<RefundResponse> Refunds, uint Version,
    bool IsLegacy = false)
{
    public static InvoiceResponse From(Invoice i) => new(
        i.Id, i.Number, i.Status, i.PaymentStatus, i.CustomerId, i.CustomerName, i.CustomerPhone, i.CustomerEmail,
        i.Currency, i.PricesIncludeTax, i.TaxPercent, i.DiscountType, i.DiscountValue,
        i.Subtotal, i.DiscountAmount, i.NetAmount, i.TaxAmount, i.Total, i.PaidAmount, i.Balance,
        i.RefundedAmount, i.RefundableAmount,
        i.IssueDate, i.IssuedAt, i.VoidReason,
        [.. i.Lines.Select(l => new InvoiceLineResponse(l.Id, l.AppointmentId, l.Description, l.ServiceDate, l.StaffName, l.Quantity, l.UnitPrice, l.Amount))],
        [.. i.Payments.OrderBy(p => p.PaidAt).Select(p => new PaymentResponse(p.Id, p.Method, p.Amount, p.Reference, p.PaidAt))],
        [.. i.Refunds.OrderBy(r => r.RefundedAt).Select(r => new RefundResponse(r.Id, r.Method, r.Amount, r.Reason, r.RefundedAt))],
        i.Version, i.IsLegacy);
}

public sealed record CreateInvoiceRequest([property: Required, MinLength(1)] IReadOnlyList<Guid> AppointmentIds);

public sealed record SetDiscountRequest(DiscountType Type, decimal Value, uint Version);

public sealed record IssueInvoiceRequest(uint Version);

public sealed record RecordPaymentRequest(
    PaymentMethod Method,
    [property: Range(typeof(decimal), "0.01", "1000000")] decimal Amount,
    [property: StringLength(Payment.ReferenceMaxLength)] string? Reference);

public sealed record VoidInvoiceRequest([property: StringLength(Invoice.VoidReasonMaxLength)] string? Reason);

public sealed record RecordRefundRequest(
    PaymentMethod Method,
    [property: Range(typeof(decimal), "0.01", "1000000")] decimal Amount,
    [property: Required, StringLength(Refund.ReasonMaxLength)] string Reason);

public sealed record EmailInvoiceRequest([property: EmailAddress, StringLength(254)] string? To);
