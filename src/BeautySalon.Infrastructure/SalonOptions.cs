namespace BeautySalon.Infrastructure;

public sealed class SalonOptions
{
    public const string SectionName = "Salon";

    /// <summary>IANA time zone of the salon, e.g. "Asia/Jerusalem" or "Europe/Berlin".</summary>
    public string TimeZone { get; set; } = "Asia/Jerusalem";
}
