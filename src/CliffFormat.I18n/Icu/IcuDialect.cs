namespace CliffFormat.I18n;

/// <summary>
///     Identifies the message syntax used by a CLIFF string.
/// </summary>
public enum IcuDialect
{
    /// <summary>
    ///     No ICU syntax is present.
    /// </summary>
    Plain = 0,

    /// <summary>
    ///     ICU MessageFormat 1.
    /// </summary>
    MessageFormat1 = 1,

    /// <summary>
    ///     Unicode MessageFormat 2.
    /// </summary>
    MessageFormat2 = 2,
}
