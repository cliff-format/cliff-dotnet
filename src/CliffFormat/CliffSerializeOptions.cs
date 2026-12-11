namespace CliffFormat;

/// <summary>
///     Controls writing canonical CLIFF.
/// </summary>
public sealed record CliffSerializeOptions
{
    /// <summary>
    ///     Gets whether to preserve the declared 1.0 or 1.1 version instead of
    ///     upgrading the document to the current version.
    /// </summary>
    public bool PreserveDeclaredVersion { get; init; } = true;
}
