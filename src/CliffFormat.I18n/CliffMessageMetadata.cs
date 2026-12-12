namespace CliffFormat.I18n;

/// <summary>
///     Describes one entry without rendering it.
/// </summary>
public sealed class CliffMessageMetadata
{
    internal CliffMessageMetadata(
        string entryId,
        string @namespace,
        string clan,
        string group,
        string id,
        string locale,
        string sourceLanguage,
        string targetLanguage,
        string variant,
        string? source,
        string? target,
        string? type,
        IReadOnlyList<string> emotions,
        string? status,
        string? context,
        int? maxWidth,
        IReadOnlyList<string> references,
        string? reviewer,
        IReadOnlyDictionary<string, string> extensions)
    {
        EntryId = entryId;
        Namespace = @namespace;
        Clan = clan;
        Group = group;
        Id = id;
        Locale = locale;
        SourceLanguage = sourceLanguage;
        TargetLanguage = targetLanguage;
        Variant = variant;
        Source = source;
        Target = target;
        Type = type;
        Emotions = emotions;
        Status = status;
        Context = context;
        MaxWidth = maxWidth;
        References = references;
        Reviewer = reviewer;
        Extensions = extensions;
    }

    /// <summary>
    ///     Gets the canonical ID.
    /// </summary>
    public string EntryId { get; }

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
    ///     Gets the requested locale.
    /// </summary>
    public string Locale { get; }

    /// <summary>
    ///     Gets the source language.
    /// </summary>
    public string SourceLanguage { get; }

    /// <summary>
    ///     Gets the target language of the resolved record.
    /// </summary>
    public string TargetLanguage { get; }

    /// <summary>
    ///     Gets the document variant tag.
    /// </summary>
    public string Variant { get; }

    /// <summary>
    ///     Gets the source text.
    /// </summary>
    public string? Source { get; }

    /// <summary>
    ///     Gets the target text.
    /// </summary>
    public string? Target { get; }

    /// <summary>
    ///     Gets the entry type.
    /// </summary>
    public string? Type { get; }

    /// <summary>
    ///     Gets the effective emotions.
    /// </summary>
    public IReadOnlyList<string> Emotions { get; }

    /// <summary>
    ///     Gets the status.
    /// </summary>
    public string? Status { get; }

    /// <summary>
    ///     Gets the effective context.
    /// </summary>
    public string? Context { get; }

    /// <summary>
    ///     Gets the effective max-width.
    /// </summary>
    public int? MaxWidth { get; }

    /// <summary>
    ///     Gets the references.
    /// </summary>
    public IReadOnlyList<string> References { get; }

    /// <summary>
    ///     Gets the reviewer.
    /// </summary>
    public string? Reviewer { get; }

    /// <summary>
    ///     Gets the extension fields.
    /// </summary>
    public IReadOnlyDictionary<string, string> Extensions { get; }
}
