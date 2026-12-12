namespace CliffFormat;

/// <summary>
///     Provides aggregate queries over diagnostics.
/// </summary>
public static class CliffDiagnosticExtensions
{
    /// <summary>
    ///     Returns whether any diagnostic is an error.
    /// </summary>
    /// <param name="diagnostics">The diagnostics to inspect.</param>
    /// <returns><see langword="true" /> when at least one diagnostic is an error.</returns>
    public static bool HasErrors(this IEnumerable<CliffDiagnostic> diagnostics)
    {
        return diagnostics.Any(diagnostic => diagnostic.Severity == CliffSeverity.Error);
    }
}
