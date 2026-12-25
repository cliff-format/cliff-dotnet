using System.Text;

namespace CliffFormat;

/// <summary>
///     Reads and writes the escaped payload of a CLIFF quoted string.
/// </summary>
public static class CliffString
{
    /// <summary>
    ///     Decodes the content of a quoted string, without its delimiters.
    /// </summary>
    /// <param name="text">
    ///     The raw content between the quotes.
    /// </param>
    /// <param name="quote">
    ///     The delimiter that surrounded the content: <c>"</c> or <c>'</c>.
    /// </param>
    /// <exception cref="FormatException">
    ///     The content contains an invalid escape or character.
    /// </exception>
    public static string Unescape(string text, char quote)
    {
        if (!TryUnescape(text, quote, out string value, out string? error))
        {
            throw new FormatException(error);
        }

        return value;
    }

    /// <summary>
    ///     Attempts to decode the content of a quoted string.
    /// </summary>
    public static bool TryUnescape(
        string? text,
        char quote,
        out string value,
        out string? error)
    {
        value = string.Empty;

        if (text is null)
        {
            error = "The string is null.";
            return false;
        }

        if (quote is not ('"' or '\''))
        {
            error = "The quote delimiter must be a double quote or a single quote.";
            return false;
        }

        var builder = new StringBuilder(text.Length);
        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];

            if (character == '\\')
            {
                index++;
                if (index >= text.Length)
                {
                    error = "The string ends with an escape character.";
                    return false;
                }

                char escape = text[index];
                switch (escape)
                {
                    case '\\':
                        builder.Append('\\');
                        break;
                    case '"' when quote == '"':
                        builder.Append('"');
                        break;
                    case '\'' when quote == '\'':
                        builder.Append('\'');
                        break;
                    case 'n':
                        builder.Append('\n');
                        break;
                    case 'r':
                        builder.Append('\r');
                        break;
                    case 't':
                        builder.Append('\t');
                        break;
                    default:
                        error = $"The escape sequence '\\{escape}' is not valid in a {QuoteName(quote)} string.";
                        return false;
                }

                continue;
            }

            if (character == quote)
            {
                error = "The string contains an unescaped delimiter.";
                return false;
            }

            if (char.IsHighSurrogate(character))
            {
                if (index + 1 >= text.Length || !char.IsLowSurrogate(text[index + 1]))
                {
                    error = "The string contains an unpaired high surrogate.";
                    return false;
                }

                builder.Append(character);
                builder.Append(text[++index]);
                continue;
            }

            if (char.IsLowSurrogate(character))
            {
                error = "The string contains an unpaired low surrogate.";
                return false;
            }

            if (character is '\t' or '\n' or '\r' || char.IsControl(character))
            {
                error = $"The string contains the raw control character U+{(int)character:X4}.";
                return false;
            }

            builder.Append(character);
        }

        value = builder.ToString();
        error = null;
        return true;
    }

    /// <summary>
    ///     Encodes a value as a canonical double-quoted CLIFF string.
    /// </summary>
    /// <exception cref="ArgumentException">
    ///     The value contains a control character or an unpaired surrogate.
    /// </exception>
    public static string Quote(string value)
    {
        Guard.NotNull(value, nameof(value));
        return QuoteExact(value.Normalize(NormalizationForm.FormC));
    }

    internal static string QuoteExact(string value)
    {

        var builder = new StringBuilder(value.Length + 2);
        builder.Append('"');

        for (int index = 0; index < value.Length; index++)
        {
            char character = value[index];
            switch (character)
            {
                case '\\':
                    builder.Append("\\\\");
                    continue;
                case '"':
                    builder.Append("\\\"");
                    continue;
                case '\n':
                    builder.Append("\\n");
                    continue;
                case '\r':
                    builder.Append("\\r");
                    continue;
                case '\t':
                    builder.Append("\\t");
                    continue;
            }

            if (char.IsHighSurrogate(character))
            {
                if (index + 1 >= value.Length || !char.IsLowSurrogate(value[index + 1]))
                {
                    throw new ArgumentException("The value contains an unpaired high surrogate.", nameof(value));
                }

                builder.Append(character);
                builder.Append(value[++index]);
                continue;
            }

            if (char.IsLowSurrogate(character))
            {
                throw new ArgumentException("The value contains an unpaired low surrogate.", nameof(value));
            }

            if (char.IsControl(character))
            {
                throw new ArgumentException(
                    $"The value contains the control character U+{(int)character:X4}, which has no CLIFF escape.",
                    nameof(value));
            }

            builder.Append(character);
        }

        builder.Append('"');
        return builder.ToString();
    }

    private static string QuoteName(char quote)
    {
        return quote == '"' ? "double-quoted" : "single-quoted";
    }
}
