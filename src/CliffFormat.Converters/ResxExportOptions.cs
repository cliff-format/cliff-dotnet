namespace CliffFormat.Converters;

/// <summary>
///     Controls the RESX export.
/// </summary>
public sealed record ResxExportOptions
{
    /// <summary>
    ///     Gets the resource base name. The default is the document's clan.
    /// </summary>
    public string? BaseName { get; init; }

    /// <summary>
    ///     Gets the key style. The default is the canonical ID.
    /// </summary>
    public ResxKeyStyle KeyStyle { get; init; } = ResxKeyStyle.CanonicalId;

    /// <summary>
    ///     Gets whether to write a comment with the source, type, status and context.
    /// </summary>
    public bool IncludeComments { get; init; } = true;

    /// <summary>
    ///     Gets whether to validate the document before exporting.
    /// </summary>
    public bool Validate { get; init; } = true;

    /// <summary>
    ///     Gets which files to write. The default writes the neutral and target
    ///     files.
    /// </summary>
    public ResxExportRole Role { get; init; } = ResxExportRole.Both;
}
