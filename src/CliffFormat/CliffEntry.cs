using System.Collections.ObjectModel;

namespace CliffFormat;

/// <summary>
///     Holds one translation entry.
/// </summary>
public sealed class CliffEntry
{
    /// <summary>Gets or sets the local message format.</summary>
    public string? Format { get; set; }

    /// <summary>Gets local field operations (assign, replace or clear).</summary>
    public IDictionary<string, string> Operations { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    ///     Gets or sets the entry ID from the <c>&lt;id&gt;</c> marker.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the one-based source line of the entry marker.
    /// </summary>
    public int Line { get; set; }

    private string? _source;

    /// <summary>Gets or sets the source-language text.</summary>
    public string Source { get => _source ?? string.Empty; set => _source = value; }

    internal bool HasSource => _source is not null;

    /// <summary>
    ///     Gets or sets the target-language text, when present.
    /// </summary>
    public string? Target { get; set; }

    /// <summary>
    ///     Gets or sets the content type tag, when it is not inherited from the group.
    /// </summary>
    public string? Type { get; set; }

    /// <summary>
    ///     Gets the emotion tags; an empty list means the field was omitted.
    /// </summary>
    public Collection<string> Emotions { get; } = [];

    /// <summary>
    ///     Gets or sets the translation status tag.
    /// </summary>
    public string? Status { get; set; }

    /// <summary>
    ///     Gets or sets the entry-level context.
    /// </summary>
    public string? Context { get; set; }

    /// <summary>
    ///     Gets or sets the maximum display width in cells.
    /// </summary>
    public int? MaxWidth { get; set; }

    /// <summary>
    ///     Gets the source references.
    /// </summary>
    public Collection<string> References { get; } = [];

    /// <summary>
    ///     Gets or sets the latest human reviewer identifier.
    /// </summary>
    public string? Reviewer { get; set; }

    /// <summary>
    ///     Gets the raw <c>x-</c> extension values keyed by field name. A value is
    ///     the CLIFF field text as written, including the quotes of a string value.
    ///     The serializer preserves a valid raw value and quotes one that is not.
    /// </summary>
    public IDictionary<string, string> Extensions { get; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
