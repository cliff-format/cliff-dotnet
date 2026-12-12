namespace CliffFormat.I18n;

/// <summary>
///     Identifies the kind of a formatted message part.
/// </summary>
public enum MessagePartKind
{
    /// <summary>
    ///     Literal text.
    /// </summary>
    Literal = 0,

    /// <summary>
    ///     A formatted expression value.
    /// </summary>
    Expression = 1,

    /// <summary>
    ///     A markup tag.
    /// </summary>
    Markup = 2,
}

/// <summary>
///     Represents one part of a formatted message.
/// </summary>
public sealed class MessagePart
{
    /// <summary>
    ///     Initializes a part.
    /// </summary>
    /// <param name="kind">The part kind.</param>
    /// <param name="value">The text value.</param>
    /// <param name="source">The source syntax, when known.</param>
    /// <param name="name">The markup or expression name, when known.</param>
    public MessagePart(MessagePartKind kind, string value, string? source = null, string? name = null)
    {
        Kind = kind;
        Value = value;
        Source = source;
        Name = name;
    }

    /// <summary>
    ///     Gets the part kind.
    /// </summary>
    public MessagePartKind Kind { get; }

    /// <summary>
    ///     Gets the formatted value.
    /// </summary>
    public string Value { get; }

    /// <summary>
    ///     Gets the source syntax, when known.
    /// </summary>
    public string? Source { get; }

    /// <summary>
    ///     Gets the expression or markup name, when known.
    /// </summary>
    public string? Name { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Value;
    }
}
