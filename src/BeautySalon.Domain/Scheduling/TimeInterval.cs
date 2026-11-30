namespace BeautySalon.Domain.Scheduling;

/// <summary>Half-open interval [Start, End).</summary>
public readonly record struct TimeInterval(DateTimeOffset Start, DateTimeOffset End)
{
    public bool Overlaps(TimeInterval other) => Start < other.End && other.Start < End;

    public bool Contains(TimeInterval other) => Start <= other.Start && other.End <= End;

    /// <summary>This interval minus all <paramref name="busy"/> intervals.</summary>
    public IReadOnlyList<TimeInterval> Subtract(IEnumerable<TimeInterval> busy)
    {
        var free = new List<TimeInterval> { this };
        foreach (var b in busy.OrderBy(b => b.Start))
        {
            var next = new List<TimeInterval>();
            foreach (var f in free)
            {
                if (!f.Overlaps(b))
                {
                    next.Add(f);
                    continue;
                }

                if (f.Start < b.Start)
                {
                    next.Add(new TimeInterval(f.Start, b.Start));
                }

                if (b.End < f.End)
                {
                    next.Add(new TimeInterval(b.End, f.End));
                }
            }

            free = next;
        }

        return free;
    }
}
