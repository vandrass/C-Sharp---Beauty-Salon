using BeautySalon.Domain.Common;
using BeautySalon.Domain.Customers;
using BeautySalon.Domain.Settings;

namespace BeautySalon.UnitTests.Common;

public class LanguagesTests
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 3, 10, 8, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("he", "he")]
    [InlineData(" RU ", "ru")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Optional_normalizes_supported_codes(string? input, string? expected) =>
        Languages.Optional(input).ShouldBe(expected);

    [Theory]
    [InlineData("fr")]
    [InlineData("hebrew")]
    public void Unsupported_language_is_rejected(string input) =>
        Should.Throw<DomainException>(() => Languages.Optional(input)).Code.ShouldBe("language.unsupported");

    [Fact]
    public void Customer_language_can_be_set_and_cleared_but_is_erased_with_the_data()
    {
        var customer = Customer.Create(new CustomerDetails("Yael", "Cohen", "0501234567", null, null, null, false), _clock);
        customer.PreferredLanguage.ShouldBeNull();

        customer.SetPreferredLanguage("RU", _clock);
        customer.PreferredLanguage.ShouldBe("ru");
        customer.SetPreferredLanguage(null, _clock);
        customer.PreferredLanguage.ShouldBeNull();

        customer.SetPreferredLanguage("he", _clock);
        customer.Anonymize(_clock);
        customer.PreferredLanguage.ShouldBeNull();
        Should.Throw<DomainException>(() => customer.SetPreferredLanguage("en", _clock)).Code.ShouldBe("customer.anonymized");
    }

    [Fact]
    public void Salon_language_defaults_to_English_and_must_be_supported()
    {
        var details = new SalonProfileDetails("Beauty Salon", null, null, null, null, "ILS", true, null);
        var salon = SalonProfile.Create(details, _clock);
        salon.Language.ShouldBe("en");

        salon.Update(details with { Language = "he" }, _clock);
        salon.Language.ShouldBe("he");
        Should.Throw<DomainException>(() => salon.Update(details with { Language = "de" }, _clock)).Code.ShouldBe("language.unsupported");
    }
}
