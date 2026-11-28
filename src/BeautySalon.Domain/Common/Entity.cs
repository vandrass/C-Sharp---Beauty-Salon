namespace BeautySalon.Domain.Common;

/// <summary>Base type for aggregate roots and entities identified by a time-ordered GUID (v7).</summary>
public abstract class Entity
{
    protected Entity() => Id = Guid.CreateVersion7();

    public Guid Id { get; private set; }

    /// <summary>Optimistic concurrency token (mapped to PostgreSQL <c>xmin</c>).</summary>
    public uint Version { get; private set; }
}
