namespace CliffFormat.I18n;

/// <summary>
///     Describes the result of merging an authoring document into a CLIFF file.
/// </summary>
public sealed class CliffCatalogMergeResult
{
    internal CliffCatalogMergeResult(
        CliffDocument document,
        IReadOnlyList<CliffI18nDiagnostic> diagnostics,
        int added,
        int updated,
        int kept)
    {
        Document = document;
        Diagnostics = diagnostics;
        Added = added;
        Updated = updated;
        Kept = kept;
    }

    /// <summary>
    ///     Gets the merged document.
    /// </summary>
    public CliffDocument Document { get; }

    /// <summary>
    ///     Gets the per-entry merge diagnostics.
    /// </summary>
    public IReadOnlyList<CliffI18nDiagnostic> Diagnostics { get; }

    /// <summary>
    ///     Gets the number of added entries.
    /// </summary>
    public int Added { get; }

    /// <summary>
    ///     Gets the number of updated entries.
    /// </summary>
    public int Updated { get; }

    /// <summary>
    ///     Gets the number of entries kept unchanged because of a conflict.
    /// </summary>
    public int Kept { get; }

    /// <summary>
    ///     Gets whether any conflict was reported.
    /// </summary>
    public bool HasConflicts => Kept > 0;
}
