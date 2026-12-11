namespace CliffFormat.Converters;

/// <summary>
///     Controls importing RESX files into a CLIFF document.
/// </summary>
public sealed record ResxImportOptions
{
    /// <summary>
    ///     Gets the CLIFF namespace. The default is <c>demo</c>.
    /// </summary>
    public string Namespace { get; init; } = "demo";

    /// <summary>
    ///     Gets the CLIFF clan. The default is <c>imported</c>.
    /// </summary>
    public string Clan { get; init; } = "imported";

    /// <summary>
    ///     Gets the source language. The default is <c>en-US</c>.
    /// </summary>
    public string SourceLanguage { get; init; } = "en-US";

    /// <summary>
    ///     Gets or sets the target language. Required unless the target file name
    ///     supplies a culture.
    /// </summary>
    public string? TargetLanguage { get; init; }

    /// <summary>
    ///     Gets the group path for keys that do not carry one. The default is <c>main</c>.
    /// </summary>
    public string Group { get; init; } = "main";

    /// <summary>
    ///     Gets the default type tag. The default is <c>sentence</c>.
    /// </summary>
    public string Type { get; init; } = "sentence";

    /// <summary>
    ///     Gets an optional status override. Without it, an entry with a target is
    ///     <c>translated</c> and an entry without a target is <c>initial</c>.
    /// </summary>
    public string? Status { get; init; }

    /// <summary>
    ///     Gets how keys are split into a group path and an entry ID.
    /// </summary>
    public ResxKeyStyle KeyStyle { get; init; } = ResxKeyStyle.CanonicalId;

    /// <summary>
    ///     Gets whether the exporter's metadata comment is read.
    /// </summary>
    public bool ParseComments { get; init; } = true;
}
