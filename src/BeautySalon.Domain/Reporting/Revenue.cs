using BeautySalon.Domain.Common;

namespace BeautySalon.Domain.Reporting;

public enum ReportGrouping
{
    Day,
    Week,
    Month,
}

/// <summary>Rules for revenue reports (ADR 0009).</summary>
public static class Revenue
{
    /// <summary>Longest range a report may cover, so one request can't scan years of invoices by accident.</summary>
    public const int MaxRangeDays = 400;

    /// <summary>Revenue of an issued invoice: what the customer was charged minus what was given back.</summary>
    public static decimal OfInvoice(decimal total, decimal refunded) => total - refunded;

    public static void EnsureValidRange(DateOnly from, DateOnly to)
    {
        if (to < from)
        {
            throw new DomainException("report.range_invalid", "The end date must be on or after the start date.");
        }

        if (to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
        {
            throw new DomainException("report.range_too_long", $"A report can cover at most {MaxRangeDays} days.");
        }
    }

    /// <summary>First day of the bucket a date falls in. Weeks start on Sunday (the salon's working week).</summary>
    public static DateOnly BucketStart(DateOnly date, ReportGrouping grouping) => grouping switch
    {
        ReportGrouping.Day => date,
        ReportGrouping.Week => date.AddDays(-(int)date.DayOfWeek),
        ReportGrouping.Month => new DateOnly(date.Year, date.Month, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(grouping)),
    };

    /// <summary>Every bucket start between two dates, so empty days/weeks/months still appear (as zero) in charts.</summary>
    public static IReadOnlyList<DateOnly> Buckets(DateOnly from, DateOnly to, ReportGrouping grouping)
    {
        EnsureValidRange(from, to);
        var result = new List<DateOnly>();
        for (var bucket = BucketStart(from, grouping); bucket <= to; bucket = Next(bucket, grouping))
        {
            result.Add(bucket);
        }

        return result;
    }

    /// <summary>
    /// Splits an invoice's revenue over its lines in proportion to their amounts, so invoice-level discounts and
    /// refunds are shared fairly between services and staff. Each share is rounded to cents and the rounding
    /// difference goes to the largest line, so the shares always add up to <paramref name="revenue"/> exactly.
    /// </summary>
    public static decimal[] Allocate(decimal revenue, IReadOnlyList<decimal> lineAmounts)
    {
        ArgumentNullException.ThrowIfNull(lineAmounts);
        var shares = new decimal[lineAmounts.Count];
        if (shares.Length == 0)
        {
            return shares;
        }

        var sum = lineAmounts.Sum();
        if (sum == 0)
        {
            shares[0] = revenue;
            return shares;
        }

        var largest = 0;
        for (var i = 0; i < shares.Length; i++)
        {
            shares[i] = Math.Round(revenue * lineAmounts[i] / sum, 2, MidpointRounding.AwayFromZero);
            if (lineAmounts[i] > lineAmounts[largest])
            {
                largest = i;
            }
        }

        shares[largest] += revenue - shares.Sum();
        return shares;
    }

    private static DateOnly Next(DateOnly bucket, ReportGrouping grouping) => grouping switch
    {
        ReportGrouping.Day => bucket.AddDays(1),
        ReportGrouping.Week => bucket.AddDays(7),
        _ => bucket.AddMonths(1),
    };
}
