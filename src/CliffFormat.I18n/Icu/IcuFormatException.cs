using System.Diagnostics.CodeAnalysis;

namespace CliffFormat.I18n;

/// <summary>
///     Represents a syntax or evaluation error in an ICU message.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "The message and optional source position are the diagnostic payload.")]
public sealed class IcuFormatException : Exception
{
    /// <summary>
    ///     Initializes a new instance.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="position">The source position, when known.</param>
    public IcuFormatException(string message, int? position = null)
        : base(position is null ? message : message + " (at " + position.Value + ")")
    {
        if (message is null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        Position = position;
    }

    /// <summary>
    ///     Gets the source position, when known.
    /// </summary>
    public int? Position { get; }
}
