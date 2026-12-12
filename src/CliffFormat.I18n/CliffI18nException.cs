namespace CliffFormat.I18n;

/// <summary>
///     Represents an entry-resolution or catalog error.
/// </summary>
public class CliffI18nException : Exception
{
    /// <summary>
    ///     Initializes a new instance with a message.
    /// </summary>
    /// <param name="message">The error message.</param>
    public CliffI18nException(string message)
        : base(message)
    {
    }

    /// <summary>
    ///     Initializes a new instance with a message and an inner exception.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The exception that caused this error.</param>
    public CliffI18nException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
///     Represents a missing catalog entry.
/// </summary>
public sealed class CliffMissingEntryException : CliffI18nException
{
    /// <summary>
    ///     Initializes a new instance.
    /// </summary>
    /// <param name="entryId">The canonical entry ID.</param>
    /// <param name="locale">The requested locale.</param>
    public CliffMissingEntryException(string entryId, string locale)
        : base($"Missing CLIFF entry '{entryId}' for locale '{locale}'.")
    {
        EntryId = entryId;
        Locale = locale;
    }

    /// <summary>
    ///     Gets the canonical entry ID.
    /// </summary>
    public string EntryId { get; }

    /// <summary>
    ///     Gets the requested locale.
    /// </summary>
    public string Locale { get; }
}

/// <summary>
///     Represents an entry ID that matches more than one catalog entry.
/// </summary>
public sealed class CliffAmbiguousEntryException : CliffI18nException
{
    /// <summary>
    ///     Initializes a new instance.
    /// </summary>
    /// <param name="entryId">The ambiguous input.</param>
    /// <param name="candidates">The matching canonical IDs.</param>
    public CliffAmbiguousEntryException(string entryId, IReadOnlyList<string> candidates)
        : base($"Entry ID '{entryId}' is ambiguous: {string.Join(", ", candidates)}.")
    {
        EntryId = entryId;
        Candidates = candidates;
    }

    /// <summary>
    ///     Gets the ambiguous input.
    /// </summary>
    public string EntryId { get; }

    /// <summary>
    ///     Gets the matching canonical IDs.
    /// </summary>
    public IReadOnlyList<string> Candidates { get; }
}
