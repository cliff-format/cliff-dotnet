namespace CliffFormat;

/// <summary>
///     Describes one parser or validator finding.
/// </summary>
/// <param name="Severity">
///     The diagnostic severity.
/// </param>
/// <param name="Code">
///     A stable code from <see cref="CliffDiagnosticCodes" />.
/// </param>
/// <param name="Message">
///     The human-readable message.
/// </param>
/// <param name="Line">
///     The one-based source line, when known.
/// </param>
/// <param name="Column">
///     The one-based source column, when known.
/// </param>
public sealed record CliffDiagnostic(
    CliffSeverity Severity,
    string Code,
    string Message,
    int? Line = null,
    int? Column = null)
{
    /// <summary>Gets the conflicting path or canonical ID.</summary>
    public string? Key { get; init; }

    /// <summary>Gets all conflicting markers in source order.</summary>
    public IReadOnlyList<(int Line, int Column, string Text)> Positions { get; init; } = [];

    /// <summary>
    ///     Gets the shared diagnostic category: <c>syntax</c>, <c>semantic</c>,
    ///     <c>vocabulary</c>, <c>icu</c>, <c>id</c>, <c>extension</c>,
    ///     <c>warning</c> or <c>style</c>.
    /// </summary>
    public string Category => CliffDiagnosticCategories.FromCode(Code, Severity);

    /// <summary>
    ///     Creates an informational diagnostic.
    /// </summary>
    /// <param name="code">A stable code from <see cref="CliffDiagnosticCodes" />.</param>
    /// <param name="message">The human-readable message.</param>
    /// <param name="line">The one-based source line, when known.</param>
    /// <param name="column">The one-based source column, when known.</param>
    /// <returns>The diagnostic.</returns>
    public static CliffDiagnostic Info(string code, string message, int? line = null, int? column = null)
    {
        return new CliffDiagnostic(CliffSeverity.Info, code, message, line, column);
    }

    /// <summary>
    ///     Creates a warning diagnostic.
    /// </summary>
    /// <param name="code">A stable code from <see cref="CliffDiagnosticCodes" />.</param>
    /// <param name="message">The human-readable message.</param>
    /// <param name="line">The one-based source line, when known.</param>
    /// <param name="column">The one-based source column, when known.</param>
    /// <returns>The diagnostic.</returns>
    public static CliffDiagnostic Warning(string code, string message, int? line = null, int? column = null)
    {
        return new CliffDiagnostic(CliffSeverity.Warning, code, message, line, column);
    }

    /// <summary>
    ///     Creates an error diagnostic.
    /// </summary>
    /// <param name="code">A stable code from <see cref="CliffDiagnosticCodes" />.</param>
    /// <param name="message">The human-readable message.</param>
    /// <param name="line">The one-based source line, when known.</param>
    /// <param name="column">The one-based source column, when known.</param>
    /// <returns>The diagnostic.</returns>
    public static CliffDiagnostic Error(string code, string message, int? line = null, int? column = null)
    {
        return new CliffDiagnostic(CliffSeverity.Error, code, message, line, column);
    }

    /// <inheritdoc />
    public override string ToString()
    {
        string location = Line is null
            ? string.Empty
            : Column is null
                ? $"line {Line}: "
                : $"line {Line}, column {Column}: ";

        return $"{location}{Severity.ToString().ToLowerInvariant()} {Code}: {Message}";
    }
}
