namespace BeautySalon.Domain.Common;

public static class Money
{
    /// <summary>Commercial rounding to agorot/cents (0.005 → 0.01).</summary>
    public static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
