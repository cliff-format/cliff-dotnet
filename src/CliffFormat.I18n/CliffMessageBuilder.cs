namespace CliffFormat.I18n;

/// <summary>
///     Reads one entry and renders it with the active locale.
/// </summary>
public sealed class CliffMessageBuilder
{
    internal CliffMessageBuilder(CliffI18n i18n, CliffScope scope, string entryId)
    {
        I18n = i18n;
        Scope = scope;
        EntryId = entryId;
    }

    /// <summary>
    ///     Gets the runtime.
    /// </summary>
    public CliffI18n I18n { get; }

    /// <summary>
    ///     Gets the scope used to resolve the entry ID.
    /// </summary>
    public CliffScope Scope { get; }

    /// <summary>
    ///     Gets the entry ID input.
    /// </summary>
    public string EntryId { get; }

    /// <summary>
    ///     Resolves the entry ID against the catalog.
    /// </summary>
    public CliffResolvedEntryId Resolve()
    {
        return I18n.Resolve(EntryId, Scope);
    }

    /// <summary>
    ///     Renders the entry.
    /// </summary>
    /// <param name="parameters">The format parameters.</param>
    /// <returns>The rendered text.</returns>
    public string Render(IReadOnlyDictionary<string, object?>? parameters = null)
    {
        return I18n.Render(this, parameters, parts: false) as string ?? string.Empty;
    }

    /// <summary>
    ///     Renders the entry as parts.
    /// </summary>
    /// <param name="parameters">The format parameters.</param>
    public IReadOnlyList<MessagePart> RenderToParts(IReadOnlyDictionary<string, object?>? parameters = null)
    {
        return (IReadOnlyList<MessagePart>)(I18n.Render(this, parameters, parts: true) ?? Array.Empty<MessagePart>());
    }

    /// <summary>
    ///     Returns the entry metadata without rendering it.
    /// </summary>
    public CliffMessageMetadata Meta()
    {
        return I18n.Metadata(this);
    }

    /// <summary>
    ///     Returns the CLIFF entry, or <see langword="null" /> when the entry is missing.
    /// </summary>
    public CliffEntry? Entry()
    {
        return I18n.FindRecord(Resolve())?.Entry;
    }

    /// <summary>
    ///     Measures the rendered display width.
    /// </summary>
    /// <param name="parameters">The format parameters.</param>
    public int Width(IReadOnlyDictionary<string, object?>? parameters = null)
    {
        return CliffDisplayWidth.Cells(Render(parameters));
    }

    /// <summary>
    ///     Returns whether the rendered text fits the effective max-width.
    /// </summary>
    /// <param name="parameters">The format parameters.</param>
    public bool Fits(IReadOnlyDictionary<string, object?>? parameters = null)
    {
        int? maxWidth = Meta().MaxWidth;
        return maxWidth is null || Width(parameters) <= maxWidth.Value;
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return Render();
    }
}
