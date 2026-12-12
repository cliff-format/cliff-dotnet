namespace CliffFormat.I18n;

/// <summary>
///     Controls how an authoring document merges into an existing CLIFF file.
/// </summary>
public sealed class CliffCatalogMergeOptions
{
    /// <summary>
    ///     Gets or sets whether entries absent from the incoming document are kept.
    ///     The default is <see langword="true" />.
    /// </summary>
    public bool KeepMissing { get; set; } = true;

    /// <summary>
    ///     Gets or sets whether reviewed and final entries may be overwritten.
    ///     The default is <see langword="false" />.
    /// </summary>
    public bool OverwriteReviewed { get; set; }

    /// <summary>
    ///     Gets or sets whether new entries are added. The default is <see langword="true" />.
    /// </summary>
    public bool AddNew { get; set; } = true;

    /// <summary>
    ///     Gets or sets whether a changed source text updates the existing entry.
    ///     The default is <see langword="true" />.
    /// </summary>
    public bool UpdateSource { get; set; } = true;

    /// <summary>
    ///     Gets or sets whether the merged document is validated before it is written.
    ///     The default is <see langword="true" />.
    /// </summary>
    public bool Validate { get; set; } = true;
}
