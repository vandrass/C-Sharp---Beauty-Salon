namespace BeautySalon.Infrastructure.LegacyImport;

/// <summary>
/// Remembers which legacy row became which new record, so the import can be re-run safely (idempotent) and the
/// reconciliation can trace every row. Kept out of the domain entities on purpose (ADR 0010).
/// </summary>
public sealed class LegacyImportMapEntry
{
    /// <summary>Legacy table, e.g. "customers", "timetable", "checks".</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>Legacy primary key as text (composite keys joined with "|").</summary>
    public string LegacyKey { get; set; } = string.Empty;

    public Guid EntityId { get; set; }
    public DateTimeOffset ImportedAt { get; set; }
}

/// <summary>One real (not dry) import, with its reconciliation report as JSON, shown in Settings → Data import.</summary>
public sealed class LegacyImportRun
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset FinishedAt { get; set; }
    public string SourceFile { get; set; } = string.Empty;
    public string Report { get; set; } = "{}";
}
