namespace CliffFormat.I18n;

/// <summary>
///     Defines the stable diagnostic codes reported by the runtime.
/// </summary>
public static class CliffI18nDiagnosticCodes
{
    /// <summary>
    ///     A requested entry does not exist.
    /// </summary>
    public const string MissingKey = "cliff.i18n.missing-key";

    /// <summary>
    ///     An input matched more than one canonical ID.
    /// </summary>
    public const string AmbiguousKey = "cliff.i18n.ambiguous-key";

    /// <summary>
    ///     The requested locale fell back to another locale.
    /// </summary>
    public const string FallbackUsed = "cliff.i18n.fallback-used";

    /// <summary>
    ///     A target was missing and the source text was used.
    /// </summary>
    public const string SourceFallback = "cliff.i18n.source-fallback";

    /// <summary>
    ///     Two documents contain the same canonical ID and locale.
    /// </summary>
    public const string DuplicateEntry = "cliff.i18n.duplicate-entry";

    /// <summary>
    ///     A rendered string exceeds the effective max-width.
    /// </summary>
    public const string WidthExceeded = "cliff.i18n.width-exceeded";

    /// <summary>
    ///     A message could not be formatted.
    /// </summary>
    public const string FormatError = "cliff.i18n.format-error";

    /// <summary>
    ///     A message uses syntax the formatter does not implement.
    /// </summary>
    public const string FormatUnsupported = "cliff.i18n.format-unsupported";

    /// <summary>
    ///     An entry ID input is empty or malformed.
    /// </summary>
    public const string InvalidEntryId = "cliff.i18n.invalid-entry-id";

    /// <summary>
    ///     A merge added an entry.
    /// </summary>
    public const string MergeAdded = "cliff.i18n.merge-added";

    /// <summary>
    ///     A merge updated an entry.
    /// </summary>
    public const string MergeUpdated = "cliff.i18n.merge-updated";

    /// <summary>
    ///     A merge kept an existing entry because of a conflict.
    /// </summary>
    public const string MergeConflict = "cliff.i18n.merge-conflict";
}
