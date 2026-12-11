namespace CliffFormat;

/// <summary>
///     Represents the result of merging one glossary document into another.
/// </summary>
/// <param name="Document">
///     The merged glossary. The input documents are not modified.
/// </param>
/// <param name="Diagnostics">
///     Added, updated and conflicting entries.
/// </param>
public sealed record CliffGlossaryMergeResult(
    CliffDocument Document,
    IReadOnlyList<CliffDiagnostic> Diagnostics)
{
    /// <summary>
    ///     Gets whether a conflict kept an existing entry unchanged.
    /// </summary>
    public bool HasConflicts => Diagnostics.Any(diagnostic =>
        diagnostic.Severity == CliffSeverity.Warning);
}
