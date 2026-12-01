using BeautySalon.Domain.Common;
using BeautySalon.Domain.Customers;

namespace BeautySalon.UnitTests.Customers;

public class CustomerTests
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 3, 10, 8, 0, 0, TimeSpan.Zero));

    private static CustomerDetails Details(
        string first = "Yael", string last = "Cohen", string? phone = "050-1234567", string? email = null,
        DateOnly? birth = null) =>
        new(first, last, phone, email, birth, null, MarketingConsent: false);

    [Fact]
    public void Create_normalizes_contact_details()
    {
        var customer = Customer.Create(Details(first: " Yael ", phone: "050 123 4567", email: "Yael@Mail.com"), _clock);

        customer.FirstName.ShouldBe("Yael");
        customer.FullName.ShouldBe("Yael Cohen");
        customer.Phone.ShouldBe("0501234567");
        customer.Email.ShouldBe("yael@mail.com");
        customer.MarketingConsent.ShouldBeFalse();
    }

    [Fact]
    public void Phone_or_email_is_required()
    {
        Should.Throw<DomainException>(() => Customer.Create(Details(phone: null, email: null), _clock))
            .Code.ShouldBe("customer.contact_required");
    }

    [Fact]
    public void Email_alone_is_enough()
    {
        Customer.Create(Details(phone: null, email: "a@b.co"), _clock).Phone.ShouldBeNull();
    }

    [Theory]
    [InlineData(2026, 3, 11)] // tomorrow
    [InlineData(1900, 1, 1)]  // more than 120 years ago
    public void Unrealistic_birth_date_is_rejected(int y, int m, int d)
    {
        Should.Throw<DomainException>(() => Customer.Create(Details(birth: new DateOnly(y, m, d)), _clock))
            .Code.ShouldBe("customer.birth_date_invalid");
    }

    [Fact]
    public void Archived_customer_cannot_be_updated()
    {
        var customer = Customer.Create(Details(), _clock);
        customer.Archive(_clock);

        Should.Throw<DomainException>(() => customer.Update(Details(first: "New"), _clock)).Code.ShouldBe("customer.archived");
    }

    [Fact]
    public void Anonymize_erases_personal_data_and_archives()
    {
        var customer = Customer.Create(Details(email: "yael@mail.com", birth: new DateOnly(1990, 5, 1)) with
        {
            Notes = "Allergic to latex",
            MarketingConsent = true,
        }, _clock);

        customer.Anonymize(_clock);

        customer.FullName.ShouldBe("Anonymized customer");
        customer.Phone.ShouldBeNull();
        customer.Email.ShouldBeNull();
        customer.BirthDate.ShouldBeNull();
        customer.Notes.ShouldBeNull();
        customer.MarketingConsent.ShouldBeFalse();
        customer.IsArchived.ShouldBeTrue();
        customer.IsAnonymized.ShouldBeTrue();
    }

    [Fact]
    public void Anonymized_customer_cannot_be_changed_restored_or_anonymized_again()
    {
        var customer = Customer.Create(Details(), _clock);
        customer.Anonymize(_clock);

        Should.Throw<DomainException>(() => customer.Update(Details(), _clock)).Code.ShouldBe("customer.anonymized");
        Should.Throw<DomainException>(() => customer.Restore(_clock)).Code.ShouldBe("customer.anonymized");
        Should.Throw<DomainException>(() => customer.Anonymize(_clock)).Code.ShouldBe("customer.anonymized");
    }
}
