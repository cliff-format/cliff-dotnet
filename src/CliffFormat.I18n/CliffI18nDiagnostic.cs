namespace CliffFormat.I18n;

/// <summary>
///     Describes one runtime or catalog finding.
/// </summary>
public sealed class CliffI18nDiagnostic
{
    /// <summary>
    ///     Initializes a new diagnostic.
    /// </summary>
    /// <param name="severity">The severity.</param>
    /// <param name="code">The stable code.</param>
    /// <param name="message">The human-readable message.</param>
    /// <param name="entryId">The canonical entry ID, when known.</param>
    /// <param name="locale">The locale, when known.</param>
    /// <param name="namespace">The namespace, when known.</param>
    /// <param name="clan">The clan, when known.</param>
    /// <param name="group">The group path, when known.</param>
    public CliffI18nDiagnostic(
        CliffSeverity severity,
        string code,
        string message,
        string? entryId = null,
        string? locale = null,
        string? @namespace = null,
        string? clan = null,
        string? group = null)
    {
        Severity = severity;
        Code = code;
        Message = message;
        EntryId = entryId;
        Locale = locale;
        Namespace = @namespace;
        Clan = clan;
        Group = group;
    }

    /// <summary>
    ///     Gets the severity.
    /// </summary>
    public CliffSeverity Severity { get; }

    /// <summary>
    ///     Gets the stable diagnostic code.
    /// </summary>
    public string Code { get; }

    /// <summary>
    ///     Gets the human-readable message.
    /// </summary>
    public string Message { get; }

    /// <summary>
    ///     Gets the canonical entry ID, when known.
    /// </summary>
    public string? EntryId { get; }

    /// <summary>
    ///     Gets the locale, when known.
    /// </summary>
    public string? Locale { get; }

    /// <summary>
    ///     Gets the namespace, when known.
    /// </summary>
    public string? Namespace { get; }

    /// <summary>
    ///     Gets the clan, when known.
    /// </summary>
    public string? Clan { get; }

    /// <summary>
    ///     Gets the group path, when known.
    /// </summary>
    public string? Group { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"{Severity}: {Code}: {Message}";
    }
}
