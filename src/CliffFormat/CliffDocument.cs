using System.Collections.ObjectModel;

namespace CliffFormat;

/// <summary>
///     Represents one parsed CLIFF document.
/// </summary>
public sealed class CliffDocument
{
    /// <summary>
    ///     Gets or sets the specification version the document declared.
    /// </summary>
    public CliffVersion SpecVersion { get; set; } = CliffVersion.Current;

    /// <summary>
    ///     Gets or sets the family-level header.
    /// </summary>
    public CliffHeader Header { get; set; } = new();

    /// <summary>
    ///     Gets the sections in authored order.
    /// </summary>
    public Collection<CliffGroup> Groups { get; } = [];

    /// <summary>
    ///     Gets or sets the source path, when the document was loaded from a file.
    /// </summary>
    public string? Path { get; set; }

    /// <summary>
    ///     Gets or sets the source text, when the document was parsed from text.
    /// </summary>
    public string? SourceText { get; set; }

    /// <summary>
    ///     Gets the repairs made by tolerant parsing.
    /// </summary>
    public Collection<CliffRepair> Repairs { get; } = [];
}
