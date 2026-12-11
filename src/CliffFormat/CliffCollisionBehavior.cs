namespace CliffFormat;

/// <summary>
///     Selects how tolerant parsing handles an identifier collision.
/// </summary>
public enum CliffCollisionBehavior
{
    /// <summary>
    ///     Append a numeric suffix until the identifier is unique.
    /// </summary>
    Disambiguate = 0,

    /// <summary>
    ///     Reject the document with a located duplicate-identifier error.
    /// </summary>
    Reject = 1
}
