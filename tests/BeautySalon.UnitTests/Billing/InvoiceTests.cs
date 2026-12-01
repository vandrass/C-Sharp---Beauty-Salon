using BeautySalon.Domain.Billing;
using BeautySalon.Domain.Common;
using BeautySalon.Domain.Scheduling;
using BeautySalon.Domain.Settings;
using BeautySalon.UnitTests.Scheduling;
using static BeautySalon.UnitTests.Scheduling.SchedulingFixture;

namespace BeautySalon.UnitTests.Billing;

public class InvoiceTests
{
    private readonly SchedulingFixture _f = new();

    private SalonProfile Salon(bool includeTax = true) =>
        SalonProfile.Create(new SalonProfileDetails("Beauty Salon", null, null, null, "512345678", "ILS", includeTax, null), _f.Clock);

    private TaxRate Vat(decimal percent = 18m) => TaxRate.Create(percent, new DateOnly(2025, 1, 1), _f.Clock);

    private Appointment Completed(int hour, Domain.Catalog.Service? service = null)
    {
        _f.Clock.Now = At(8);
        var a = Appointment.Book(_f.Yael, _f.Dana, service ?? _f.Manicure, At(hour), null, _f.Clock);
        a.Complete(_f.Clock);
        return a;
    }

    private Invoice Draft(bool includeTax = true, params Appointment[] appointments) =>
        Invoice.CreateDraft(_f.Yael, appointments.Length > 0 ? appointments : [Completed(9)], Salon(includeTax), Vat(), _f.Clock);

    [Fact]
    public void Prices_including_vat_split_into_net_and_tax()
    {
        var invoice = Draft(true, Completed(9), Completed(11)); // 2 × 90.00

        invoice.Subtotal.ShouldBe(180m);
        invoice.Total.ShouldBe(180m);
        invoice.TaxAmount.ShouldBe(27.46m);   // 180 × 18 / 118 = 27.457…
        invoice.NetAmount.ShouldBe(152.54m);
        invoice.Lines.Count.ShouldBe(2);
        invoice.Status.ShouldBe(InvoiceStatus.Draft);
        invoice.Number.ShouldBeNull();
    }

    [Fact]
    public void Prices_excluding_vat_add_tax_on_top()
    {
        var invoice = Draft(false);

        invoice.NetAmount.ShouldBe(90m);
        invoice.TaxAmount.ShouldBe(16.20m);
        invoice.Total.ShouldBe(106.20m);
    }

    [Theory]
    [InlineData(DiscountType.Percent, 10, 9.00, 81.00)]
    [InlineData(DiscountType.Amount, 15.50, 15.50, 74.50)]
    [InlineData(DiscountType.None, 0, 0, 90.00)]
    public void Discount_reduces_the_total_before_vat_is_split(DiscountType type, double value, double expectedDiscount, double expectedTotal)
    {
        var invoice = Draft();

        invoice.SetDiscount(type, (decimal)value, _f.Clock);

        invoice.DiscountAmount.ShouldBe((decimal)expectedDiscount);
        invoice.Total.ShouldBe((decimal)expectedTotal);
        (invoice.NetAmount + invoice.TaxAmount).ShouldBe(invoice.Total);
    }

    [Theory]
    [InlineData(DiscountType.Percent, 0)]
    [InlineData(DiscountType.Percent, 101)]
    [InlineData(DiscountType.Amount, 90.01)]
    [InlineData(DiscountType.Amount, 1.001)]
    public void Invalid_discounts_are_rejected(DiscountType type, double value)
    {
        Should.Throw<DomainException>(() => Draft().SetDiscount(type, (decimal)value, _f.Clock)).Code.ShouldBe("invoice.invalid_discount");
    }

    [Fact]
    public void Only_completed_appointments_of_one_customer_can_be_invoiced()
    {
        _f.Clock.Now = At(8);
        var booked = Appointment.Book(_f.Yael, _f.Dana, _f.Manicure, At(14), null, _f.Clock);

        Should.Throw<DomainException>(() => Invoice.CreateDraft(_f.Yael, [booked], Salon(), Vat(), _f.Clock))
            .Code.ShouldBe("invoice.not_completed");
        Should.Throw<DomainException>(() => Invoice.CreateDraft(_f.Yael, [], Salon(), Vat(), _f.Clock))
            .Code.ShouldBe("invoice.no_lines");
    }

    [Fact]
    public void Issue_assigns_a_number_and_uses_the_vat_of_the_issue_date()
    {
        var invoice = Draft();

        invoice.Issue(2026, 7, new DateOnly(2026, 12, 6), _f.Yael, TaxRate.Create(17m, new DateOnly(2020, 1, 1), _f.Clock), _f.Clock);

        invoice.Number.ShouldBe("2026-0007");
        invoice.Status.ShouldBe(InvoiceStatus.Issued);
        invoice.TaxPercent.ShouldBe(17m);
        invoice.TaxAmount.ShouldBe(13.08m); // 90 × 17 / 117
        Should.Throw<DomainException>(() => invoice.SetDiscount(DiscountType.Percent, 5, _f.Clock)).Code.ShouldBe("invoice.invalid_status");
    }

    [Fact]
    public void Payments_track_the_balance_and_cannot_overpay()
    {
        var invoice = Draft();
        invoice.Issue(2026, 1, new DateOnly(2026, 12, 6), _f.Yael, Vat(), _f.Clock);

        invoice.RecordPayment(PaymentMethod.Cash, 50m, null, _f.Clock);
        invoice.PaymentStatus.ShouldBe(PaymentStatus.PartiallyPaid);
        invoice.Balance.ShouldBe(40m);

        Should.Throw<DomainException>(() => invoice.RecordPayment(PaymentMethod.Card, 40.01m, null, _f.Clock)).Code.ShouldBe("payment.overpaid");

        invoice.RecordPayment(PaymentMethod.Card, 40m, "auth 1234", _f.Clock);
        invoice.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        invoice.Balance.ShouldBe(0m);
    }

    [Fact]
    public void Refunds_credit_the_invoice_and_cannot_exceed_what_was_paid()
    {
        var invoice = Draft();
        invoice.Issue(2026, 3, new DateOnly(2026, 12, 6), _f.Yael, Vat(), _f.Clock);
        invoice.RecordPayment(PaymentMethod.Card, 90m, null, _f.Clock);

        invoice.RecordRefund(PaymentMethod.Card, 30m, "Chipped polish", _f.Clock);

        invoice.RefundedAmount.ShouldBe(30m);
        invoice.RefundableAmount.ShouldBe(60m);
        invoice.Balance.ShouldBe(0m); // credited, not owed again
        invoice.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        Should.Throw<DomainException>(() => invoice.RecordRefund(PaymentMethod.Card, 60.01m, "x", _f.Clock)).Code.ShouldBe("refund.too_much");
        Should.Throw<DomainException>(() => invoice.RecordRefund(PaymentMethod.Card, 1m, " ", _f.Clock)).Code.ShouldBe("refund.reason_required");

        invoice.RecordRefund(PaymentMethod.Card, 60m, "Customer unhappy", _f.Clock);
        invoice.PaymentStatus.ShouldBe(PaymentStatus.Refunded);
    }

    [Fact]
    public void Draft_cannot_take_payments()
    {
        Should.Throw<DomainException>(() => Draft().RecordPayment(PaymentMethod.Cash, 10m, null, _f.Clock)).Code.ShouldBe("invoice.invalid_status");
    }

    [Fact]
    public void Void_releases_the_appointments_but_not_with_payments()
    {
        var paid = Draft();
        paid.Issue(2026, 1, new DateOnly(2026, 12, 6), _f.Yael, Vat(), _f.Clock);
        paid.RecordPayment(PaymentMethod.Cash, 10m, null, _f.Clock);
        Should.Throw<DomainException>(() => paid.Void("Mistake", _f.Clock)).Code.ShouldBe("invoice.has_payments");
        paid.RecordRefund(PaymentMethod.Cash, 10m, "Issued by mistake", _f.Clock);
        paid.Void("Mistake", _f.Clock); // allowed once everything paid was refunded
        paid.Status.ShouldBe(InvoiceStatus.Void);

        var unpaid = Draft();
        unpaid.Issue(2026, 2, new DateOnly(2026, 12, 6), _f.Yael, Vat(), _f.Clock);
        unpaid.Void("Wrong customer", _f.Clock);

        unpaid.Status.ShouldBe(InvoiceStatus.Void);
        unpaid.Number.ShouldBe("2026-0002"); // number stays used
        unpaid.Lines.ShouldAllBe(l => !l.Active);
    }

    [Fact]
    public void Legacy_receipt_is_issued_paid_and_keeps_its_own_number_and_total()
    {
        var issuedAt = new DateTimeOffset(2021, 8, 16, 17, 0, 0, TimeSpan.Zero);
        var invoice = Invoice.ImportLegacy(
            38, _f.Yael, new DateOnly(2021, 8, 16), issuedAt,
            [new LegacyLine("Make Up", new DateOnly(2021, 8, 16), "William Ava", 117m), new LegacyLine("Hair Styling", null, null, 175.5m)],
            292.5m, 17m, "ILS", _f.Clock);

        invoice.IsLegacy.ShouldBeTrue();
        invoice.Number.ShouldBe("L-38");
        invoice.NumberSequence.ShouldBeNull(); // the gapless series of new invoices is untouched
        invoice.Status.ShouldBe(InvoiceStatus.Issued);
        invoice.Total.ShouldBe(292.5m);
        invoice.TaxAmount.ShouldBe(42.5m); // 292.50 × 17 / 117
        invoice.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        invoice.Payments.Single().PaidAt.ShouldBe(issuedAt);
        invoice.Lines.Select(l => l.StaffName).ShouldBe(["William Ava", null]);
    }

    [Fact]
    public void Legacy_lines_must_add_up_to_the_receipt_total()
    {
        Should.Throw<DomainException>(() => Invoice.ImportLegacy(
                1, _f.Yael, new DateOnly(2021, 8, 16), DateTimeOffset.UtcNow, [new LegacyLine("Make Up", null, null, 100m)], 117m, 17m, "ILS", _f.Clock))
            .Code.ShouldBe("invoice.legacy_total_mismatch");
        Should.Throw<DomainException>(() => Invoice.ImportLegacy(
                1, _f.Yael, new DateOnly(2021, 8, 16), DateTimeOffset.UtcNow, [], 0m, 17m, "ILS", _f.Clock))
            .Code.ShouldBe("invoice.no_lines");
    }
}

public class TaxRateTests
{
    private readonly FixedClock _clock = new(DateTimeOffset.UnixEpoch);

    [Fact]
    public void The_rate_in_force_on_a_date_is_used()
    {
        TaxRate[] rates =
        [
            TaxRate.Create(17m, new DateOnly(2015, 10, 1), _clock),
            TaxRate.Create(18m, new DateOnly(2025, 1, 1), _clock),
        ];

        TaxRate.For(new DateOnly(2024, 12, 31), rates).Percent.ShouldBe(17m);
        TaxRate.For(new DateOnly(2025, 1, 1), rates).Percent.ShouldBe(18m);
        Should.Throw<DomainException>(() => TaxRate.For(new DateOnly(2010, 1, 1), rates)).Code.ShouldBe("tax.no_rate");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(51)]
    [InlineData(17.555)]
    public void Invalid_rates_are_rejected(double percent) =>
        Should.Throw<DomainException>(() => TaxRate.Create((decimal)percent, new DateOnly(2025, 1, 1), _clock)).Code.ShouldBe("tax.invalid_rate");

}
