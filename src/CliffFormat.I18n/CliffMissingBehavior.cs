namespace CliffFormat.I18n;

/// <summary>
///     Selects the result when a requested entry is missing.
/// </summary>
public enum CliffMissingBehavior
{
    /// <summary>
    ///     Return the requested entry ID.
    /// </summary>
    Key = 0,

    /// <summary>
    ///     Return an empty string.
    /// </summary>
    Empty = 1,

    /// <summary>
    ///     Return the source text when a source record exists.
    /// </summary>
    Source = 2,

    /// <summary>
    ///     Throw a <see cref="CliffMissingEntryException" />.
    /// </summary>
    Throw = 3,
}
