using System.Collections.ObjectModel;

namespace CliffFormat;

/// <summary>
///     Represents a CLIFF document error that a caller chose to receive as an exception.
/// </summary>
public sealed class CliffFormatException : FormatException
{
    private IReadOnlyList<CliffRepair> _repairs =
        new ReadOnlyCollection<CliffRepair>(Array.Empty<CliffRepair>());

    /// <summary>
    ///     Initializes an exception without a message.
    /// </summary>
    public CliffFormatException()
    {
    }

    /// <summary>
    ///     Initializes an exception without a source location.
    /// </summary>
    public CliffFormatException(string message)
        : base(message)
    {
    }

    /// <summary>
    ///     Initializes an exception with an underlying cause.
    /// </summary>
    public CliffFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    ///     Initializes an exception with a one-based source location.
    /// </summary>
    public CliffFormatException(
        string message,
        int line,
        string? text = null,
        int? column = null,
        string? code = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Line = line;
        Text = text;
        Column = column;
        Code = code;
    }

    /// <summary>
    ///     Gets the one-based source line, when known.
    /// </summary>
    public int? Line { get; }

    /// <summary>
    ///     Gets the source text of the line, when known.
    /// </summary>
    public string? Text { get; }

    /// <summary>
    ///     Gets the one-based source column, when known.
    /// </summary>
    public int? Column { get; }

    /// <summary>
    ///     Gets the stable diagnostic code, when known.
    /// </summary>
    public string? Code { get; }

    /// <summary>Gets the full validation batch when tolerant parsing fails after collection.</summary>
    public IReadOnlyList<CliffDiagnostic> Diagnostics { get; internal set; } = [];

    /// <summary>
    ///     Gets the shared diagnostic category, or <see langword="null" /> when the
    ///     exception has no diagnostic code.
    /// </summary>
    public string? Category => Code is null
        ? null
        : CliffDiagnosticCategories.FromCode(Code, CliffSeverity.Error);

    /// <summary>
    ///     Gets the tolerant repairs that were applied before the error.
    /// </summary>
    public IReadOnlyList<CliffRepair> Repairs
    {
        get => _repairs;
        internal set => _repairs = value is ReadOnlyCollection<CliffRepair>
            ? value
            : new ReadOnlyCollection<CliffRepair>(value.ToList());
    }
}
