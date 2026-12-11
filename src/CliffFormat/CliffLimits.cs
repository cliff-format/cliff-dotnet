namespace CliffFormat;

/// <summary>
///     Defines the default resource limits for untrusted input.
/// </summary>
public static class CliffLimits
{
    /// <summary>
    ///     The default maximum document size in UTF-8 bytes (16 MiB).
    /// </summary>
    public const int DefaultMaxDocumentBytes = 16 * 1024 * 1024;

    /// <summary>
    ///     The default maximum number of physical lines (1,000,000).
    /// </summary>
    public const int DefaultMaxLines = 1_000_000;

    /// <summary>
    ///     The default maximum length of one physical line in characters (64 KiB).
    /// </summary>
    public const int DefaultMaxLineLength = 64 * 1024;

    /// <summary>
    ///     The default maximum length of one decoded string in characters (1 MiB).
    /// </summary>
    public const int DefaultMaxStringLength = 1024 * 1024;

    /// <summary>
    ///     The default maximum number of segments in a group path.
    /// </summary>
    public const int DefaultMaxGroupPathSegments = 32;

    /// <summary>
    ///     The default maximum number of items in a list.
    /// </summary>
    public const int DefaultMaxListItems = 1024;

    /// <summary>
    ///     The default maximum number of entries in a document.
    /// </summary>
    public const int DefaultMaxEntries = 100_000;
}
