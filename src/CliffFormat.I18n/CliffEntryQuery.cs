namespace CliffFormat.I18n;

/// <summary>
///     Selects catalog entries by scope, locale, status and target presence.
/// </summary>
public sealed class CliffEntryQuery
{
    /// <summary>
    ///     Gets or sets the namespace filter.
    /// </summary>
    public string? Namespace { get; set; }

    /// <summary>
    ///     Gets or sets the clan filter.
    /// </summary>
    public string? Clan { get; set; }

    /// <summary>
    ///     Gets or sets the group filter.
    /// </summary>
    public string? Group { get; set; }

    /// <summary>
    ///     Gets or sets the locale filter. <c>all</c> includes every target language.
    /// </summary>
    public string Locale { get; set; } = "all";

    /// <summary>
    ///     Gets or sets the accepted statuses. An empty value accepts every status.
    /// </summary>
    public IList<string> Statuses { get; } = new List<string>();

    /// <summary>
    ///     Gets or sets the required target presence.
    /// </summary>
    public CliffTargetPresence Target { get; set; } = CliffTargetPresence.Any;
}

/// <summary>
///     Selects entries by whether a target value exists.
/// </summary>
public enum CliffTargetPresence
{
    /// <summary>
    ///     Accept entries with and without a target.
    /// </summary>
    Any = 0,

    /// <summary>
    ///     Accept entries with a target.
    /// </summary>
    Present = 1,

    /// <summary>
    ///     Accept entries without a target.
    /// </summary>
    Missing = 2,
}
