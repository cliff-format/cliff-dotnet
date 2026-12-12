namespace CliffFormat.I18n;

/// <summary>
///     Represents one catalog entry together with the document that owns it.
/// </summary>
public sealed class CliffMessageRecord
{
    internal CliffMessageRecord(
        string canonicalId,
        string @namespace,
        string clan,
        string group,
        string id,
        string locale,
        string sourceLanguage,
        string variant,
        CliffDocument document,
        CliffGroup groupRef,
        CliffEntry entry)
    {
        CanonicalId = canonicalId;
        Namespace = @namespace;
        Clan = clan;
        Group = group;
        Id = id;
        Locale = locale;
        SourceLanguage = sourceLanguage;
        Variant = variant;
        Document = document;
        GroupRef = groupRef;
        Entry = entry;
    }

    /// <summary>
    ///     Gets the canonical ID.
    /// </summary>
    public string CanonicalId { get; }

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
    ///     Gets the target language of the owning document.
    /// </summary>
    public string Locale { get; }

    /// <summary>
    ///     Gets the source language of the owning document.
    /// </summary>
    public string SourceLanguage { get; }

    /// <summary>
    ///     Gets the document variant tag.
    /// </summary>
    public string Variant { get; }

    /// <summary>
    ///     Gets the owning document.
    /// </summary>
    public CliffDocument Document { get; }

    /// <summary>
    ///     Gets the owning group.
    /// </summary>
    public CliffGroup GroupRef { get; }

    /// <summary>
    ///     Gets the entry.
    /// </summary>
    public CliffEntry Entry { get; }
}
