using System.Globalization;
using System.Text;

namespace CliffFormat.I18n;

internal static class Mf1Formatter
{
    public static string Format(
        string message,
        IReadOnlyDictionary<string, object?> values,
        CultureInfo culture)
    {
        List<Mf1Node> nodes = Mf1Parser.Parse(message);
        var builder = new StringBuilder(message.Length);
        Render(nodes, values, culture, null, builder, null);
        return builder.ToString();
    }

    public static IReadOnlyList<MessagePart> FormatToParts(
        string message,
        IReadOnlyDictionary<string, object?> values,
        CultureInfo culture)
    {
        List<Mf1Node> nodes = Mf1Parser.Parse(message);
        var builder = new StringBuilder(message.Length);
        var parts = new List<MessagePart>();
        Render(nodes, values, culture, null, builder, parts);
        Flush(builder, parts);
        return parts;
    }

    private static void Render(
        List<Mf1Node> nodes,
        IReadOnlyDictionary<string, object?> values,
        CultureInfo culture,
        decimal? pound,
        StringBuilder builder,
        List<MessagePart>? parts)
    {
        foreach (Mf1Node node in nodes)
        {
            switch (node)
            {
                case Mf1Text text:
                    builder.Append(text.Text);
                    break;

                case Mf1Pound:
                    Flush(builder, parts);
                    string number = FormatNumber(pound ?? 0m, null, culture);
                    if (parts is null)
                    {
                        builder.Append(number);
                    }
                    else
                    {
                        parts.Add(new MessagePart(MessagePartKind.Expression, number, "#"));
                    }

                    break;

                case Mf1Argument argument:
                    RenderArgument(argument, values, culture, builder, parts);
                    break;

                case Mf1Plural plural:
                    RenderPlural(plural, values, culture, builder, parts);
                    break;

                case Mf1Select select:
                    RenderSelect(select, values, culture, pound, builder, parts);
                    break;
            }
        }
    }

    private static void RenderArgument(
        Mf1Argument argument,
        IReadOnlyDictionary<string, object?> values,
        CultureInfo culture,
        StringBuilder builder,
        List<MessagePart>? parts)
    {
        if (!values.TryGetValue(argument.Name, out object? value) || value is null)
        {
            string missing = "{" + argument.Name + "}";
            if (parts is null)
            {
                builder.Append(missing);
            }
            else
            {
                parts.Add(new MessagePart(MessagePartKind.Expression, missing, null, argument.Name));
            }

            return;
        }

        Flush(builder, parts);
        string text = argument.Type switch
        {
            "number" => FormatNumber(ToDecimal(value), argument.Style, culture),
            "date" => FormatDate(value, argument.Style, culture),
            "time" => FormatTime(value, argument.Style, culture),
            _ => Convert.ToString(value, culture) ?? string.Empty
        };
        if (parts is null)
        {
            builder.Append(text);
        }
        else
        {
            parts.Add(new MessagePart(MessagePartKind.Expression, text, name: argument.Name));
        }
    }

    private static void RenderPlural(
        Mf1Plural plural,
        IReadOnlyDictionary<string, object?> values,
        CultureInfo culture,
        StringBuilder builder,
        List<MessagePart>? parts)
    {
        decimal value = values.TryGetValue(plural.Name, out object? raw) ? ToDecimal(raw) : 0m;
        string selector = SelectPlural(plural, value, culture);
        if (!plural.Cases.TryGetValue(selector, out List<Mf1Node>? nodes))
        {
            if (!plural.Cases.TryGetValue("other", out nodes))
            {
                throw new IcuFormatException($"Plural message has no '{selector}' or 'other' case.");
            }
        }

        Render(nodes, values, culture, value - plural.Offset, builder, parts);
    }

    private static string SelectPlural(Mf1Plural plural, decimal value, CultureInfo culture)
    {
        foreach (KeyValuePair<string, List<Mf1Node>> pair in plural.Cases)
        {
            if (pair.Key.Length > 1 && pair.Key[0] == '=')
            {
                if (decimal.TryParse(pair.Key.Substring(1), NumberStyles.Number, CultureInfo.InvariantCulture,
                        out decimal exact) && exact == value)
                {
                    return pair.Key;
                }
            }
        }

        return PluralRules.Select(culture.Name, value, plural.Ordinal);
    }

    private static void RenderSelect(
        Mf1Select select,
        IReadOnlyDictionary<string, object?> values,
        CultureInfo culture,
        decimal? pound,
        StringBuilder builder,
        List<MessagePart>? parts)
    {
        string value = values.TryGetValue(select.Name, out object? raw)
            ? Convert.ToString(raw, CultureInfo.InvariantCulture) ?? string.Empty
            : string.Empty;
        if (!select.Cases.TryGetValue(value, out List<Mf1Node>? nodes))
        {
            if (!select.Cases.TryGetValue("other", out nodes))
            {
                throw new IcuFormatException($"Select message has no '{value}' or 'other' case.");
            }
        }

        Render(nodes, values, culture, pound, builder, parts);
    }

    internal static string FormatNumber(decimal value, string? style, CultureInfo culture)
    {
        string? trimmed = style?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return value.ToString("#,##0.###", culture);
        }

        if (trimmed == "integer")
        {
            return value.ToString("#,##0", culture);
        }

        if (trimmed == "percent")
        {
            return value.ToString("P", culture);
        }

        if (trimmed == "currency")
        {
            return value.ToString("C", culture);
        }

        if (trimmed!.StartsWith("::", StringComparison.Ordinal))
        {
            return IcuNumberSkeleton.Format(trimmed.Substring(2), value, culture);
        }

        return value.ToString("#,##0.###", culture);
    }

    internal static string FormatDate(object value, string? style, CultureInfo culture)
    {
        DateTime date = ToDateTime(value);
        string? trimmed = style?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return date.ToString("d", culture);
        }

        if (trimmed!.StartsWith("::", StringComparison.Ordinal))
        {
            return IcuDateSkeleton.Format(trimmed.Substring(2), date, culture);
        }

        return trimmed switch
        {
            "short" => date.ToString(culture.DateTimeFormat.ShortDatePattern, culture),
            "medium" => date.ToString(culture.DateTimeFormat.ShortDatePattern, culture),
            "long" => date.ToString(culture.DateTimeFormat.LongDatePattern, culture),
            "full" => date.ToString(culture.DateTimeFormat.LongDatePattern, culture),
            _ => date.ToString(culture.DateTimeFormat.ShortDatePattern, culture)
        };
    }

    internal static string FormatTime(object value, string? style, CultureInfo culture)
    {
        DateTime date = ToDateTime(value);
        string? trimmed = style?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return date.ToString("t", culture);
        }

        if (trimmed!.StartsWith("::", StringComparison.Ordinal))
        {
            return IcuDateSkeleton.Format(trimmed.Substring(2), date, culture);
        }

        return trimmed switch
        {
            "short" => date.ToString(culture.DateTimeFormat.ShortTimePattern, culture),
            "medium" => date.ToString(culture.DateTimeFormat.ShortTimePattern, culture),
            "long" => date.ToString(culture.DateTimeFormat.LongTimePattern, culture),
            "full" => date.ToString(culture.DateTimeFormat.LongTimePattern, culture),
            _ => date.ToString(culture.DateTimeFormat.ShortTimePattern, culture)
        };
    }

    internal static decimal ToDecimal(object? value)
    {
        return value switch
        {
            null => 0m,
            decimal number => number,
            double number => (decimal)number,
            float number => (decimal)number,
            sbyte number => number,
            byte number => number,
            short number => number,
            ushort number => number,
            int number => number,
            uint number => number,
            long number => number,
            ulong number => number,
            string text => decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsed)
                ? parsed
                : 0m,
            _ => Convert.ToDecimal(value, CultureInfo.InvariantCulture)
        };
    }

    private static DateTime ToDateTime(object value)
    {
        return value switch
        {
            DateTime date => date,
            DateTimeOffset offset => offset.DateTime,
            string text => DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None,
                out DateTime parsed)
                ? parsed
                : DateTime.MinValue,
            _ => Convert.ToDateTime(value, CultureInfo.InvariantCulture)
        };
    }

    private static void Flush(StringBuilder builder, List<MessagePart>? parts)
    {
        if (parts is not null && builder.Length > 0)
        {
            parts.Add(new MessagePart(MessagePartKind.Literal, builder.ToString()));
            builder.Clear();
        }
    }
}

internal abstract class Mf1Node;

internal sealed class Mf1Text(string text) : Mf1Node
{
    public string Text { get; } = text;
}

internal sealed class Mf1Pound : Mf1Node;

internal sealed class Mf1Argument(string name, string? type, string? style) : Mf1Node
{
    public string Name { get; } = name;

    public string? Type { get; } = type;

    public string? Style { get; } = style;
}

internal sealed class Mf1Plural(string name, decimal offset, bool ordinal, Dictionary<string, List<Mf1Node>> cases)
    : Mf1Node
{
    public string Name { get; } = name;

    public decimal Offset { get; } = offset;

    public bool Ordinal { get; } = ordinal;

    public Dictionary<string, List<Mf1Node>> Cases { get; } = cases;
}

internal sealed class Mf1Select(string name, Dictionary<string, List<Mf1Node>> cases) : Mf1Node
{
    public string Name { get; } = name;

    public Dictionary<string, List<Mf1Node>> Cases { get; } = cases;
}

internal sealed class Mf1Parser
{
    private readonly string _text;
    private int _index;

    private Mf1Parser(string text)
    {
        _text = text;
    }

    public static List<Mf1Node> Parse(string text)
    {
        var parser = new Mf1Parser(text);
        return parser.ParseMessage('\0', false);
    }

    private List<Mf1Node> ParseMessage(char terminator, bool plural)
    {
        var nodes = new List<Mf1Node>();
        var text = new StringBuilder();
        while (_index < _text.Length)
        {
            char current = _text[_index];
            if (current == terminator)
            {
                Flush(nodes, text);
                _index++;
                return nodes;
            }

            if (current == '\'')
            {
                text.Append(ReadApostrophe(plural));
                continue;
            }

            if (current == '{')
            {
                Flush(nodes, text);
                nodes.Add(ParseArgument(plural));
                continue;
            }

            if (current == '#' && plural)
            {
                Flush(nodes, text);
                nodes.Add(new Mf1Pound());
                _index++;
                continue;
            }

            text.Append(current);
            _index++;
        }

        Flush(nodes, text);
        if (terminator != '\0')
        {
            throw new IcuFormatException("Unterminated message.", _index);
        }

        return nodes;
    }

    private Mf1Node ParseArgument(bool parentPlural)
    {
        int start = _index;
        _index++;
        SkipWhitespace();
        string name = ReadName();
        SkipWhitespace();
        if (_index >= _text.Length)
        {
            throw new IcuFormatException("Unterminated argument.", start);
        }

        if (_text[_index] == '}')
        {
            _index++;
            return new Mf1Argument(name, null, null);
        }

        if (_text[_index] != ',')
        {
            throw new IcuFormatException("Expected ',' after an argument name.", _index);
        }

        _index++;
        SkipWhitespace();
        string type = ReadWord();
        SkipWhitespace();
        if (type is "plural" or "selectordinal" or "select")
        {
            if (_index < _text.Length && _text[_index] == ',')
            {
                _index++;
            }

            return type == "select"
                ? new Mf1Select(name, ParseCases(parentPlural))
                : ParsePlural(name, type == "selectordinal");
        }

        string? style = null;
        if (_index < _text.Length && _text[_index] == ',')
        {
            _index++;
            int styleStart = _index;
            while (_index < _text.Length && _text[_index] != '}')
            {
                _index++;
            }

            style = _text.Substring(styleStart, _index - styleStart).Trim();
            if (style is not null && style.Length >= 2 && style[0] == '\'' && style[style.Length - 1] == '\'')
            {
                style = style.Substring(1, style.Length - 2);
            }
        }

        SkipWhitespace();
        if (_index >= _text.Length || _text[_index] != '}')
        {
            throw new IcuFormatException("Unterminated argument.", start);
        }

        _index++;
        return new Mf1Argument(name, type, style);
    }

    private Mf1Plural ParsePlural(string name, bool ordinal)
    {
        decimal offset = 0m;
        var cases = new Dictionary<string, List<Mf1Node>>(StringComparer.Ordinal);
        while (true)
        {
            SkipWhitespace();
            if (_index >= _text.Length)
            {
                throw new IcuFormatException("Unterminated plural message.", _index);
            }

            if (_text[_index] == '}')
            {
                _index++;
                break;
            }

            if (string.CompareOrdinal(_text, _index, "offset:", 0, 7) == 0)
            {
                _index += 7;
                int start = _index;
                while (_index < _text.Length && (char.IsDigit(_text[_index]) || _text[_index] == '.'))
                {
                    _index++;
                }

                offset = decimal.Parse(_text.Substring(start, _index - start), CultureInfo.InvariantCulture);
                continue;
            }

            string selector = ReadSelector();
            SkipWhitespace();
            if (_index >= _text.Length || _text[_index] != '{')
            {
                throw new IcuFormatException("Expected '{' in a plural case.", _index);
            }

            _index++;
            List<Mf1Node> body = ParseMessage('}', true);
            cases[selector] = body;
        }

        return new Mf1Plural(name, offset, ordinal, cases);
    }

    private Dictionary<string, List<Mf1Node>> ParseCases(bool pluralSubMessage)
    {
        var cases = new Dictionary<string, List<Mf1Node>>(StringComparer.Ordinal);
        while (true)
        {
            SkipWhitespace();
            if (_index >= _text.Length)
            {
                throw new IcuFormatException("Unterminated select message.", _index);
            }

            if (_text[_index] == '}')
            {
                _index++;
                break;
            }

            string selector = ReadSelector();
            SkipWhitespace();
            if (_index >= _text.Length || _text[_index] != '{')
            {
                throw new IcuFormatException("Expected '{' in a select case.", _index);
            }

            _index++;
            List<Mf1Node> body = ParseMessage('}', pluralSubMessage);
            cases[selector] = body;
        }

        return cases;
    }

    private string ReadName()
    {
        int start = _index;
        while (_index < _text.Length && (char.IsLetterOrDigit(_text[_index]) || _text[_index] is '_' or '-'))
        {
            _index++;
        }

        if (_index == start)
        {
            throw new IcuFormatException("Expected an argument name.", _index);
        }

        return _text.Substring(start, _index - start);
    }

    private string ReadWord()
    {
        int start = _index;
        while (_index < _text.Length && (char.IsLetterOrDigit(_text[_index]) || _text[_index] is '_' or '-'))
        {
            _index++;
        }

        return _text.Substring(start, _index - start).ToLowerInvariant();
    }

    private string ReadSelector()
    {
        int start = _index;
        while (_index < _text.Length && !char.IsWhiteSpace(_text[_index]) && _text[_index] != '{' &&
               _text[_index] != '}')
        {
            _index++;
        }

        return _text.Substring(start, _index - start);
    }

    private string ReadApostrophe(bool plural)
    {
        _index++;
        if (_index >= _text.Length)
        {
            return "'";
        }

        if (_text[_index] == '\'')
        {
            _index++;
            return "'";
        }

        char next = _text[_index];
        if (next != '{' && next != '}' && next != '#' && next != '\'')
        {
            return "'";
        }

        var text = new StringBuilder();
        while (_index < _text.Length)
        {
            char current = _text[_index];
            if (current == '\'')
            {
                if (_index + 1 < _text.Length && _text[_index + 1] == '\'')
                {
                    text.Append('\'');
                    _index += 2;
                    continue;
                }

                _index++;
                return text.ToString();
            }

            text.Append(current);
            _index++;
        }

        return text.ToString();
    }

    private void SkipWhitespace()
    {
        while (_index < _text.Length && char.IsWhiteSpace(_text[_index]))
        {
            _index++;
        }
    }

    private static void Flush(List<Mf1Node> nodes, StringBuilder text)
    {
        if (text.Length == 0)
        {
            return;
        }

        nodes.Add(new Mf1Text(text.ToString()));
        text.Clear();
    }
}
