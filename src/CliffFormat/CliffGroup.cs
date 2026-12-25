using System.Collections.ObjectModel;

namespace CliffFormat;

/// <summary>
///     Holds one section, its inherited metadata, and its entries.
/// </summary>
public sealed class CliffGroup
{
    /// <summary>Gets or sets the local message format.</summary>
    public string? Format { get; set; }

    /// <summary>Gets local field operations (assign, replace or clear).</summary>
    public IDictionary<string, string> Operations { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    ///     Gets or sets the complete dotted group path, such as <c>video.advanced</c>.
    /// </summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the one-based source line of the section marker.
    /// </summary>
    public int Line { get; set; }

    /// <summary>
    ///     Gets or sets the section-level context inherited by entries.
    /// </summary>
    public string? Context { get; set; }

    /// <summary>
    ///     Gets or sets the inherited content type tag.
    /// </summary>
    public string? Type { get; set; }

    /// <summary>
    ///     Gets the inherited emotion tags.
    /// </summary>
    public Collection<string> Emotions { get; } = [];

    /// <summary>
    ///     Gets or sets the inherited maximum display width in cells.
    /// </summary>
    public int? MaxWidth { get; set; }

    /// <summary>
    ///     Gets the entries in authored order.
    /// </summary>
    public Collection<CliffEntry> Entries { get; } = [];

    /// <summary>
    ///     Gets the raw <c>x-</c> extension values keyed by field name. A value is
    ///     the CLIFF field text as written, including the quotes of a string value.
    ///     The serializer preserves a valid raw value and quotes one that is not.
    /// </summary>
    public IDictionary<string, string> Extensions { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    ///     Gets the effective type for an entry, applying group inheritance.
    /// </summary>
    /// <param name="entry">The entry to query.</param>
    /// <returns>The entry type, the group type, or <see langword="null" />.</returns>
    public string? GetEffectiveType(CliffEntry entry)
    {
        Guard.NotNull(entry, nameof(entry));
        return entry.Type ?? Type;
    }

    /// <summary>
    ///     Gets the effective maximum width for an entry, applying group inheritance.
    /// </summary>
    /// <param name="entry">The entry to query.</param>
    /// <returns>The entry width, the group width, or <see langword="null" />.</returns>
    public int? GetEffectiveMaxWidth(CliffEntry entry)
    {
        Guard.NotNull(entry, nameof(entry));
        return entry.MaxWidth ?? MaxWidth;
    }

    /// <summary>
    ///     Gets the effective emotions for an entry. An explicit entry list wins,
    ///     then the group list, then the type-based default from CLIFF 1.1 §12.2.
    /// </summary>
    /// <param name="entry">The entry to query.</param>
    /// <returns>The effective emotion tags.</returns>
    public IReadOnlyList<string> GetEffectiveEmotions(CliffEntry entry)
    {
        Guard.NotNull(entry, nameof(entry));
        if (entry.Emotions.Count > 0)
        {
            return new ReadOnlyCollection<string>(entry.Emotions);
        }

        if (Emotions.Count > 0)
        {
            return new ReadOnlyCollection<string>(Emotions);
        }

        return GetEffectiveType(entry) is "dialogue" or "monologue" or "idiom"
            ? ["neutral"]
            : ["objective"];
    }

    /// <summary>
    ///     Gets the effective context for an entry, joining group and entry
    ///     context with a single space per CLIFF 1.1 §9.
    /// </summary>
    /// <param name="entry">The entry to query.</param>
    /// <returns>The merged context, or an empty string.</returns>
    public string GetEffectiveContext(CliffEntry entry)
    {
        Guard.NotNull(entry, nameof(entry));
        string groupContext = Context ?? string.Empty;
        string entryContext = entry.Context ?? string.Empty;
        if (groupContext.Length == 0)
        {
            return entryContext;
        }

        return entryContext.Length == 0 ? groupContext : $"{groupContext} {entryContext}";
    }
}
