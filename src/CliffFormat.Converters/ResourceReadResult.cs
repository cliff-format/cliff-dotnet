namespace CliffFormat.Converters;

/// <summary>
///     Represents an imported document and any key-mapping diagnostics.
/// </summary>
public sealed record ResourceReadResult(
    CliffDocument Document,
    IReadOnlyList<CliffDiagnostic> Diagnostics)
{
    /// <summary>Gets whether the import produced errors.</summary>
    public bool HasErrors => Diagnostics.HasErrors();
}
