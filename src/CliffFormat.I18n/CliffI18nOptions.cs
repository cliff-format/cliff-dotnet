namespace CliffFormat.I18n;

/// <summary>
///     Configures a <see cref="CliffI18n" /> runtime.
/// </summary>
public sealed class CliffI18nOptions
{
    /// <summary>
    ///     Gets or sets the active locale. The default is <c>en-US</c>.
    /// </summary>
    public string Locale { get; set; } = "en-US";

    /// <summary>
    ///     Gets or sets the locale used before the source language when the active
    ///     locale has no record.
    /// </summary>
    public string? FallbackLocale { get; set; }

    /// <summary>
    ///     Gets the documents loaded at construction time.
    /// </summary>
    public IList<CliffDocument> Resources { get; } = new List<CliffDocument>();

    /// <summary>
    ///     Gets the explicit aliases from an input to a canonical ID.
    /// </summary>
    public IDictionary<string, string> Aliases { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    ///     Gets or sets whether an ambiguous entry ID throws instead of selecting the
    ///     first candidate. The default is <see langword="true" />.
    /// </summary>
    public bool StrictEntryIds { get; set; } = true;

    /// <summary>
    ///     Gets or sets the behavior when an entry is missing. The default is
    ///     <see cref="CliffMissingBehavior.Key" />.
    /// </summary>
    public CliffMissingBehavior Missing { get; set; } = CliffMissingBehavior.Key;

    /// <summary>
    ///     Gets or sets whether rendering checks the effective max-width. The default is
    ///     <see langword="false" />.
    /// </summary>
    public bool EnforceMaxWidth { get; set; }

    /// <summary>
    ///     Gets or sets whether a document added as text uses tolerant parsing.
    /// </summary>
    public bool Tolerant { get; set; }

    /// <summary>
    ///     Gets or sets the MessageFormat 2 function registry. The built-in registry is
    ///     used when this is <see langword="null" />.
    /// </summary>
    public IcuFunctionRegistry? IcuFunctions { get; set; }

    /// <summary>
    ///     Gets or sets whether formatted values are wrapped in Unicode bidi isolates.
    ///     The default is <see langword="false" />.
    /// </summary>
    public bool BidiIsolation { get; set; }

    /// <summary>
    ///     Gets or sets parameters supplied to every format call.
    /// </summary>
    public IReadOnlyDictionary<string, object?>? DefaultParameters { get; set; }

    /// <summary>
    ///     Gets or sets the callback invoked for every diagnostic.
    /// </summary>
    public Action<CliffI18nDiagnostic>? OnDiagnostic { get; set; }
}
