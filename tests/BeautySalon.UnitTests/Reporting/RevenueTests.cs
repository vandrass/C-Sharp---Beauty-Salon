using System.Globalization;
using BeautySalon.Domain.Common;
using BeautySalon.Domain.Reporting;

namespace BeautySalon.UnitTests.Reporting;

public class RevenueTests
{
    [Fact]
    public void Revenue_is_total_minus_refunds() => Revenue.OfInvoice(200m, 50m).ShouldBe(150m);

    [Theory]
    [InlineData("2026-12-01", ReportGrouping.Day, "2026-12-01")]
    [InlineData("2026-12-02", ReportGrouping.Week, "2026-11-29")] // Wednesday → Sunday
    [InlineData("2026-11-29", ReportGrouping.Week, "2026-11-29")] // Sunday stays
    [InlineData("2026-12-31", ReportGrouping.Month, "2026-12-01")]
    public void Bucket_start(string date, ReportGrouping grouping, string expected) =>
        Revenue.BucketStart(DateOnly.Parse(date, CultureInfo.InvariantCulture), grouping).ShouldBe(DateOnly.Parse(expected, CultureInfo.InvariantCulture));

    [Fact]
    public void Buckets_cover_the_range_including_empty_ones()
    {
        Revenue.Buckets(new DateOnly(2026, 1, 30), new DateOnly(2026, 3, 2), ReportGrouping.Month)
            .ShouldBe([new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1), new DateOnly(2026, 3, 1)]);
        Revenue.Buckets(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 3), ReportGrouping.Day).Count.ShouldBe(3);
    }

    [Fact]
    public void Range_must_be_ordered_and_bounded()
    {
        Should.Throw<DomainException>(() => Revenue.EnsureValidRange(new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 1)))
            .Code.ShouldBe("report.range_invalid");
        Should.Throw<DomainException>(() => Revenue.EnsureValidRange(new DateOnly(2025, 1, 1), new DateOnly(2026, 6, 1)))
            .Code.ShouldBe("report.range_too_long");
    }

    [Fact]
    public void Allocation_is_proportional_and_adds_up_exactly()
    {
        // 3 lines of 100 with a 10% discount and a ₪20 refund: 270 − 20 = 250, which doesn't divide by 3.
        var shares = Revenue.Allocate(250m, [100m, 100m, 100m]);

        shares.Sum().ShouldBe(250m);
        shares.ShouldAllBe(s => s >= 83.33m && s <= 83.34m);
    }

    [Fact]
    public void Allocation_follows_line_amounts()
    {
        Revenue.Allocate(90m, [200m, 100m]).ShouldBe([60m, 30m]);
    }

    [Fact]
    public void Allocation_handles_free_lines_and_no_lines()
    {
        Revenue.Allocate(0m, [0m, 0m]).ShouldBe([0m, 0m]);
        Revenue.Allocate(10m, []).ShouldBeEmpty();
    }
}
