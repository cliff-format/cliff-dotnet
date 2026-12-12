using System.Diagnostics.CodeAnalysis;

namespace CliffFormat.I18n;

/// <summary>
///     Represents an entry-resolution or catalog error.
/// </summary>
public class CliffI18nException : Exception
{
    /// <summary>
    ///     Initializes a new instance without a message.
    /// </summary>
    public CliffI18nException()
    {
    }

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
[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "An entry ID and locale are required for a useful exception.")]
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
        if (entryId is null)
        {
            throw new ArgumentNullException(nameof(entryId));
        }

        if (locale is null)
        {
            throw new ArgumentNullException(nameof(locale));
        }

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
[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "An entry ID and candidate list are required for a useful exception.")]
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
        if (entryId is null)
        {
            throw new ArgumentNullException(nameof(entryId));
        }

        if (candidates is null)
        {
            throw new ArgumentNullException(nameof(candidates));
        }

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
