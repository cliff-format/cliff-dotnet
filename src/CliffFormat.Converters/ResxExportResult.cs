namespace CliffFormat.Converters;

/// <summary>
///     Represents the result of a RESX export.
/// </summary>
/// <param name="Files">
///     The generated files in neutral-then-target order.
/// </param>
/// <param name="Diagnostics">
///     The validation diagnostics collected before export.
/// </param>
public sealed record ResxExportResult(
    IReadOnlyList<ResxFile> Files,
    IReadOnlyList<CliffDiagnostic> Diagnostics)
{
    /// <summary>
    ///     Gets whether validation reported at least one error.
    /// </summary>
    public bool HasErrors => Diagnostics.HasErrors();
}
