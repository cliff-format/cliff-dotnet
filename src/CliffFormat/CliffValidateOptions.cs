namespace CliffFormat;

/// <summary>
///     Controls validation beyond the mandatory rules.
/// </summary>
public sealed record CliffValidateOptions
{
    /// <summary>
    ///     Gets whether layout recommendations are promoted from warnings to errors.
    /// </summary>
    public bool CheckLayout { get; init; }

    /// <summary>
    ///     Gets whether to report style-guide deviations as warnings.
    /// </summary>
    public bool CheckStyle { get; init; }

    /// <summary>
    ///     Gets whether to check rendered target widths against <c>max-width</c>.
    ///     The default is <see langword="false" />; a violation is reported as a
    ///     warning, because width is a recommendation rather than a conformance
    ///     requirement in CLIFF 1.1.
    /// </summary>
    public bool CheckWidth { get; init; }

    /// <summary>
    ///     Gets representative argument values used when checking ICU variants.
    ///     A missing value occupies one cell.
    /// </summary>
    public IReadOnlyDictionary<string, string>? IcuArguments { get; init; }
}
