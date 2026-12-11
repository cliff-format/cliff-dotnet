namespace CliffFormat.Converters;

/// <summary>
///     Represents the result of a RESX import.
/// </summary>
/// <param name="Document">
///     The imported document.
/// </param>
/// <param name="Diagnostics">
///     Import warnings, such as normalized keys or target-only entries.
/// </param>
public sealed record ResxImportResult(
    CliffDocument Document,
    IReadOnlyList<CliffDiagnostic> Diagnostics)
{
    /// <summary>
    ///     Gets whether the import reported an error.
    /// </summary>
    public bool HasErrors => Diagnostics.Any(diagnostic => diagnostic.Severity == CliffSeverity.Error);
}
