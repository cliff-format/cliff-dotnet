namespace CliffFormat.I18n;

/// <summary>
///     Binds a namespace, clan and optional group to a <see cref="CliffI18n" /> runtime.
/// </summary>
public sealed class CliffScope
{
    internal CliffScope(CliffI18n i18n, string @namespace, string clan, string? group)
    {
        I18n = i18n;
        Namespace = @namespace;
        Clan = clan;
        Group = group;
    }

    /// <summary>
    ///     Gets the runtime.
    /// </summary>
    public CliffI18n I18n { get; }

    /// <summary>
    ///     Gets the namespace.
    /// </summary>
    public string Namespace { get; }

    /// <summary>
    ///     Gets the clan.
    /// </summary>
    public string Clan { get; }

    /// <summary>
    ///     Gets the group prefix, when the scope binds one.
    /// </summary>
    public string? Group { get; }

    /// <summary>
    ///     Gets a message builder for an entry ID input.
    /// </summary>
    /// <param name="entryId">A canonical, colon, slash, clan, group or unique entry ID.</param>
    public CliffMessageBuilder this[string entryId] => new(I18n, this, entryId);

    /// <summary>
    ///     Renders an entry ID input.
    /// </summary>
    /// <param name="entryId">The entry ID input.</param>
    /// <param name="parameters">The format parameters.</param>
    /// <returns>The rendered text.</returns>
    public string Render(string entryId, IReadOnlyDictionary<string, object?>? parameters = null)
    {
        return this[entryId].Render(parameters);
    }

    /// <summary>
    ///     Returns whether the entry exists in the catalog.
    /// </summary>
    /// <param name="entryId">The entry ID input.</param>
    public bool Has(string entryId)
    {
        return I18n.Resolve(entryId, this).Exists;
    }

    /// <summary>
    ///     Returns the CLIFF entry, or <see langword="null" />.
    /// </summary>
    /// <param name="entryId">The entry ID input.</param>
    public CliffEntry? Entry(string entryId)
    {
        return I18n.FindRecord(I18n.Resolve(entryId, this))?.Entry;
    }

    /// <summary>
    ///     Returns metadata for an entry ID input.
    /// </summary>
    /// <param name="entryId">The entry ID input.</param>
    public CliffMessageMetadata Meta(string entryId)
    {
        return this[entryId].Meta();
    }

    /// <summary>
    ///     Returns the canonical IDs that belong to this scope.
    /// </summary>
    public IReadOnlyList<string> EntryIds()
    {
        return I18n.EntryIds(this);
    }
}
