namespace CliffFormat.Converters;

/// <summary>
///     Supplies the CLIFF metadata that a foreign resource format does not carry.
/// </summary>
public sealed record ResourceReadOptions
{
    /// <summary>Gets the namespace used for imported entries.</summary>
    public string Namespace { get; init; } = "imported";

    /// <summary>Gets the clan used for imported entries.</summary>
    public string Clan { get; init; } = "imported";

    /// <summary>Gets the source language used for imported entries.</summary>
    public string SourceLanguage { get; init; } = "en-US";

    /// <summary>Gets the target language used for imported entries.</summary>
    public string TargetLanguage { get; init; } = "en-US";

    /// <summary>Gets the group used when the key has no group path.</summary>
    public string Group { get; init; } = "main";

    /// <summary>Gets the entry type used when the format has no type metadata.</summary>
    public string Type { get; init; } = "sentence";

    /// <summary>Gets the optional status override.</summary>
    public string? Status { get; init; }

    /// <summary>
    ///     Gets whether a format with one value treats that value as target text.
    /// </summary>
    public bool ValueIsTarget { get; init; } = true;
}
