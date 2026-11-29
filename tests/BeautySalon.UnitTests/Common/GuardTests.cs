using BeautySalon.Domain.Common;

namespace BeautySalon.UnitTests.Common;

public class GuardTests
{
    [Theory]
    [InlineData("050-123 4567", "0501234567")]
    [InlineData("+972 (50) 123-4567", "+972501234567")]
    [InlineData("  03.555.1234 ", "035551234")]
    public void Phone_is_normalized_to_digits(string input, string expected) =>
        Guard.OptionalPhone(input, "x").ShouldBe(expected);

    [Theory]
    [InlineData("12345")]            // too short
    [InlineData("1234567890123456")] // too long
    [InlineData("050-ABC-4567")]     // letters
    public void Invalid_phone_is_rejected(string input) =>
        Should.Throw<DomainException>(() => Guard.OptionalPhone(input, "x")).Code.ShouldBe("x_invalid");

    [Fact]
    public void Blank_optional_values_become_null()
    {
        Guard.OptionalPhone("  ", "x").ShouldBeNull();
        Guard.OptionalEmail("", "x").ShouldBeNull();
        Guard.OptionalText(" ", 10, "x", "X").ShouldBeNull();
    }

    [Theory]
    [InlineData("Anna@Example.COM", "anna@example.com")]
    [InlineData(" a.b@c.co ", "a.b@c.co")]
    public void Email_is_trimmed_and_lowercased(string input, string expected) =>
        Guard.OptionalEmail(input, "x").ShouldBe(expected);

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("a@b")]
    [InlineData("Anna <anna@example.com>")]
    public void Invalid_email_is_rejected(string input) =>
        Should.Throw<DomainException>(() => Guard.OptionalEmail(input, "x")).Code.ShouldBe("x_invalid");
}
