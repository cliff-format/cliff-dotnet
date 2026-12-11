namespace CliffFormat;

/// <summary>
///     Maps a stable diagnostic code to the shared category vocabulary used by
///     the Python and JavaScript implementations.
/// </summary>
internal static class CliffDiagnosticCategories
{
    /// <summary>
    ///     Returns the category for a code and severity.
    /// </summary>
    public static string FromCode(string? code, CliffSeverity severity)
    {
        if (string.IsNullOrEmpty(code))
        {
            return "syntax";
        }

        if (code!.StartsWith("cliff.icu.", StringComparison.Ordinal))
        {
            return "icu";
        }

        if (severity == CliffSeverity.Warning)
        {
            return code switch
            {
                CliffDiagnosticCodes.Style => "style",
                CliffDiagnosticCodes.UnknownField => "extension",
                _ => "warning",
            };
        }

        return code switch
        {
            CliffDiagnosticCodes.Width => "warning",
            CliffDiagnosticCodes.LayoutMismatch => "semantic",
            CliffDiagnosticCodes.Style => "style",
            CliffDiagnosticCodes.UnknownField => "semantic",
            CliffDiagnosticCodes.StatusConsistency => "semantic",
            CliffDiagnosticCodes.InvalidTag => "vocabulary",
            CliffDiagnosticCodes.InvalidName => "id",
            CliffDiagnosticCodes.DuplicateEntryId => "id",
            CliffDiagnosticCodes.DuplicateCanonicalId => "id",
            CliffDiagnosticCodes.DuplicateGroup => "id",
            CliffDiagnosticCodes.Syntax => "syntax",
            CliffDiagnosticCodes.InvalidInteger => "syntax",
            CliffDiagnosticCodes.InvalidString => "syntax",
            _ => "semantic",
        };
    }
}
