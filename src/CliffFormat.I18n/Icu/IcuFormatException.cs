namespace CliffFormat.I18n;

/// <summary>
///     Represents a syntax or evaluation error in an ICU message.
/// </summary>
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
        Position = position;
    }

    /// <summary>
    ///     Gets the source position, when known.
    /// </summary>
    public int? Position { get; }
}
