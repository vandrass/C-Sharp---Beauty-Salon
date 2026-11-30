using BeautySalon.Domain.Catalog;
using BeautySalon.Domain.Common;

namespace BeautySalon.UnitTests.Catalog;

public class ServiceTests
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 1, 15, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Create_trims_input_and_sets_timestamps()
    {
        var service = Service.Create("  Gel manicure  ", "  ", 60, 120.50m, _clock);

        service.Name.ShouldBe("Gel manicure");
        service.Description.ShouldBeNull();
        service.DurationMinutes.ShouldBe(60);
        service.Price.ShouldBe(120.50m);
        service.CreatedAt.ShouldBe(_clock.Now);
        service.IsArchived.ShouldBeFalse();
        service.Id.ShouldNotBe(Guid.Empty);
    }

    [Theory]
    [InlineData("", 60, 10, "service.name_required")]
    [InlineData("   ", 60, 10, "service.name_required")]
    [InlineData("Cut", 0, 10, "service.invalid_duration")]
    [InlineData("Cut", 3, 10, "service.invalid_duration")]
    [InlineData("Cut", 33, 10, "service.invalid_duration")]
    [InlineData("Cut", 605, 10, "service.invalid_duration")]
    [InlineData("Cut", 30, -1, "service.invalid_price")]
    [InlineData("Cut", 30, 100001, "service.invalid_price")]
    public void Create_rejects_invalid_values(string name, int duration, double price, string expectedCode)
    {
        var ex = Should.Throw<DomainException>(() => Service.Create(name, null, duration, (decimal)price, _clock));
        ex.Code.ShouldBe(expectedCode);
    }

    [Fact]
    public void Create_rejects_more_than_two_decimals()
    {
        var ex = Should.Throw<DomainException>(() => Service.Create("Cut", null, 30, 10.001m, _clock));
        ex.Code.ShouldBe("service.invalid_price");
    }

    [Fact]
    public void Create_rejects_too_long_name()
    {
        var ex = Should.Throw<DomainException>(() => Service.Create(new string('x', 101), null, 30, 10m, _clock));
        ex.Code.ShouldBe("service.name_too_long");
    }

    [Fact]
    public void Update_changes_values_and_touches_updated_at()
    {
        var service = Service.Create("Cut", null, 30, 50m, _clock);
        _clock.Now = _clock.Now.AddHours(1);

        service.Update("Cut & style", "With blow-dry", 45, 70m, _clock);

        service.Name.ShouldBe("Cut & style");
        service.DurationMinutes.ShouldBe(45);
        service.Price.ShouldBe(70m);
        service.UpdatedAt.ShouldBe(_clock.Now);
        service.CreatedAt.ShouldBe(_clock.Now.AddHours(-1));
    }

    [Fact]
    public void Archived_service_cannot_be_updated_until_restored()
    {
        var service = Service.Create("Cut", null, 30, 50m, _clock);
        service.Archive(_clock);

        Should.Throw<DomainException>(() => service.Update("Cut", null, 30, 60m, _clock)).Code.ShouldBe("service.archived");

        service.Restore(_clock);
        service.Update("Cut", null, 30, 60m, _clock);
        service.Price.ShouldBe(60m);
    }

    [Fact]
    public void Archive_is_idempotent()
    {
        var service = Service.Create("Cut", null, 30, 50m, _clock);
        service.Archive(_clock);
        var firstArchivedAt = service.ArchivedAt;
        _clock.Now = _clock.Now.AddDays(1);

        service.Archive(_clock);

        service.ArchivedAt.ShouldBe(firstArchivedAt);
    }
}
