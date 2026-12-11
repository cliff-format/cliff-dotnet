namespace CliffFormat;

/// <summary>
///     Provides aggregate queries over diagnostics.
/// </summary>
public static class CliffDiagnosticExtensions
{
    /// <summary>
    ///     Returns whether any diagnostic is an error.
    /// </summary>
    public static bool HasErrors(this IEnumerable<CliffDiagnostic> diagnostics)
    {
        return diagnostics.Any(diagnostic => diagnostic.Severity == CliffSeverity.Error);
    }
}
