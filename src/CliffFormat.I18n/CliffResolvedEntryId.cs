namespace CliffFormat.I18n;

/// <summary>
///     Represents the result of resolving an entry ID input against the catalog.
/// </summary>
public sealed class CliffResolvedEntryId
{
    internal CliffResolvedEntryId(
        string @namespace,
        string clan,
        string group,
        string id,
        string canonicalId,
        bool exists,
        bool ambiguous,
        IReadOnlyList<string> candidates)
    {
        Namespace = @namespace;
        Clan = clan;
        Group = group;
        Id = id;
        CanonicalId = canonicalId;
        Exists = exists;
        IsAmbiguous = ambiguous;
        Candidates = candidates;
    }

    /// <summary>
    ///     Gets the namespace.
    /// </summary>
    public string Namespace { get; }

    /// <summary>
    ///     Gets the clan.
    /// </summary>
    public string Clan { get; }

    /// <summary>
    ///     Gets the group path.
    /// </summary>
    public string Group { get; }

    /// <summary>
    ///     Gets the entry ID.
    /// </summary>
    public string Id { get; }

    /// <summary>
    ///     Gets the canonical ID.
    /// </summary>
    public string CanonicalId { get; }

    /// <summary>
    ///     Gets whether a catalog record exists for this ID.
    /// </summary>
    public bool Exists { get; }

    /// <summary>
    ///     Gets whether the input matched more than one record.
    /// </summary>
    public bool IsAmbiguous { get; }

    /// <summary>
    ///     Gets the matching canonical IDs when the input was ambiguous.
    /// </summary>
    public IReadOnlyList<string> Candidates { get; }
}
