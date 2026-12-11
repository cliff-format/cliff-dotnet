namespace CliffFormat;

/// <summary>
///     Classifies a <see cref="CliffDiagnostic" />.
/// </summary>
public enum CliffSeverity
{
    /// <summary>
    ///     Informational; no action is required.
    /// </summary>
    Info,

    /// <summary>
    ///     A recommendation was not followed; the document remains valid.
    /// </summary>
    Warning,

    /// <summary>
    ///     The document violates a rule and is not conforming.
    /// </summary>
    Error
}
