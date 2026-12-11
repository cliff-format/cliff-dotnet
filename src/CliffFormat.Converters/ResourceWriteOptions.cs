namespace CliffFormat.Converters;

/// <summary>Selects the key emitted by a converter.</summary>
public enum ResourceKeyStyle
{
    /// <summary>Emit <c>namespace.clan.group.entry</c>.</summary>
    CanonicalId = 0,

    /// <summary>Emit the entry ID alone; collisions are an error.</summary>
    EntryId = 1
}

/// <summary>Controls resource writing.</summary>
public sealed record ResourceWriteOptions
{
    /// <summary>Gets the key style.</summary>
    public ResourceKeyStyle KeyStyle { get; init; } = ResourceKeyStyle.CanonicalId;

    /// <summary>Gets whether target text is preferred when a format has one value.</summary>
    public bool UseTarget { get; init; } = true;

    /// <summary>Gets whether metadata comments are emitted where the format supports them.</summary>
    public bool IncludeMetadata { get; init; } = true;
}
