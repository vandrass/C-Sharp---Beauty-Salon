namespace BeautySalon.Infrastructure.Persistence;

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    /// <summary>Apply EF Core migrations on startup. Convenient for free hosting without a release step.</summary>
    public bool MigrateOnStartup { get; set; }

    /// <summary>First owner account. Created only if no user with this email exists.</summary>
    public string? OwnerEmail { get; set; }
    public string? OwnerPassword { get; set; }

    /// <summary>Insert demo services (development / staging only).</summary>
    public bool DemoData { get; set; }
}
