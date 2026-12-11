namespace CliffFormat;

/// <summary>
///     Controls reading a CLIFF document.
/// </summary>
public sealed record CliffParseOptions
{
    /// <summary>
    ///     Gets whether to apply the tolerant repairs of Appendix C.
    /// </summary>
    /// <remarks>
    ///     Tolerant parsing applies the seven relaxations of Appendix C and records
    ///     every repair in <see cref="CliffDocument.Repairs" />.
    /// </remarks>
    public bool Tolerant { get; init; }

    /// <summary>
    ///     Gets how tolerant parsing handles identifier collisions.
    /// </summary>
    public CliffCollisionBehavior CollisionBehavior { get; init; } = CliffCollisionBehavior.Disambiguate;

    /// <summary>
    ///     Gets the maximum document size in UTF-8 bytes.
    /// </summary>
    public int MaxDocumentBytes { get; init; } = CliffLimits.DefaultMaxDocumentBytes;

    /// <summary>
    ///     Gets the maximum number of physical lines.
    /// </summary>
    public int MaxLines { get; init; } = CliffLimits.DefaultMaxLines;

    /// <summary>
    ///     Gets the maximum length of one physical line in characters.
    /// </summary>
    public int MaxLineLength { get; init; } = CliffLimits.DefaultMaxLineLength;

    /// <summary>
    ///     Gets the maximum length of one decoded string in characters.
    /// </summary>
    public int MaxStringLength { get; init; } = CliffLimits.DefaultMaxStringLength;

    /// <summary>
    ///     Gets the maximum number of segments in a group path.
    /// </summary>
    public int MaxGroupPathSegments { get; init; } = CliffLimits.DefaultMaxGroupPathSegments;

    /// <summary>
    ///     Gets the maximum number of items in a list.
    /// </summary>
    public int MaxListItems { get; init; } = CliffLimits.DefaultMaxListItems;

    /// <summary>
    ///     Gets the maximum number of entries in a document.
    /// </summary>
    public int MaxEntries { get; init; } = CliffLimits.DefaultMaxEntries;
}
