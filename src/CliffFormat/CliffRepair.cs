namespace CliffFormat;

/// <summary>
///     Describes one repair made by tolerant parsing.
/// </summary>
/// <param name="Line">
///     The one-based source line, or zero when the repair has no line.
/// </param>
/// <param name="Category">
///     The repair category, such as <c>tag-quote</c> or <c>list-shape</c>.
/// </param>
/// <param name="Message">
///     The human-readable description.
/// </param>
/// <param name="Before">
///     The text before the repair, when available.
/// </param>
/// <param name="After">
///     The text after the repair, when available.
/// </param>
public sealed record CliffRepair(
    int Line,
    string Category,
    string Message,
    string? Before = null,
    string? After = null)
{
    /// <inheritdoc />
    public override string ToString()
    {
        string detail = string.IsNullOrEmpty(Before) && string.IsNullOrEmpty(After)
            ? Message
            : $"{Message} (was '{Before}', now '{After}')";
        return $"line {Line}: [{Category}] {detail}";
    }
}
