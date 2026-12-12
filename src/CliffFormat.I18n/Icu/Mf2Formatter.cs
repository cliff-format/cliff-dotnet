using System.Globalization;
using System.Text;

namespace CliffFormat.I18n;

internal static class Mf2Formatter
{
    public static string Format(
        string message,
        IReadOnlyDictionary<string, object?> values,
        IcuFormatOptions options)
    {
        Mf2Message model = Mf2Parser.Parse(message);
        var builder = new StringBuilder(message.Length);
        Render(model, values, options, builder, null);
        return builder.ToString();
    }

    public static IReadOnlyList<MessagePart> FormatToParts(
        string message,
        IReadOnlyDictionary<string, object?> values,
        IcuFormatOptions options)
    {
        Mf2Message model = Mf2Parser.Parse(message);
        var builder = new StringBuilder(message.Length);
        var parts = new List<MessagePart>();
        Render(model, values, options, builder, parts);
        Flush(builder, parts);
        return parts;
    }

    private static void Render(
        Mf2Message model,
        IReadOnlyDictionary<string, object?> values,
        IcuFormatOptions options,
        StringBuilder builder,
        List<MessagePart>? parts)
    {
        var locals = new Dictionary<string, object?>(StringComparer.Ordinal);
        var functions = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (Mf2Declaration declaration in model.Declarations)
        {
            object? value = Evaluate(declaration.Expression, values, locals);
            if (declaration.Name is not null)
            {
                locals[declaration.Name] = value;
                functions[declaration.Name] = declaration.Expression.Function;
            }
        }

        Mf2Pattern? pattern = model.Pattern;
        if (pattern is null && model.Variants.Count > 0)
        {
            pattern = SelectVariant(model, values, locals, functions, options);
        }

        if (pattern is null)
        {
            return;
        }

        RenderPattern(pattern, values, locals, functions, options, builder, parts);
    }

    private static Mf2Pattern SelectVariant(
        Mf2Message model,
        IReadOnlyDictionary<string, object?> values,
        Dictionary<string, object?> locals,
        Dictionary<string, string?> functions,
        IcuFormatOptions options)
    {
        var selectors = new List<(Mf2Expression Expression, object? Value, string? Function)>(model.Selectors.Count);
        foreach (Mf2Expression selector in model.Selectors)
        {
            string? function = selector.Function;
            if (function is null && selector.Variable is not null)
            {
                functions.TryGetValue(selector.Variable, out function);
            }

            selectors.Add((selector, Evaluate(selector, values, locals), function));
        }

        Mf2Variant? best = null;
        int bestScore = -1;
        foreach (Mf2Variant variant in model.Variants)
        {
            if (variant.Keys.Count != selectors.Count)
            {
                continue;
            }

            bool matches = true;
            int score = 0;
            for (int index = 0; index < selectors.Count; index++)
            {
                string key = variant.Keys[index];
                object? selectorValue = selectors[index].Value;
                if (string.Equals(selectors[index].Function, "offset", StringComparison.Ordinal) &&
                    decimal.TryParse(
                        ResolveOptions(selectors[index].Expression, values, locals, options.Culture)
                            .TryGetValue("add", out string? add)
                            ? add
                            : "0", NumberStyles.Number, CultureInfo.InvariantCulture, out decimal offset) &&
                    selectorValue is not null)
                {
                    selectorValue = Mf1Formatter.ToDecimal(selectorValue) + offset;
                }

                if (!MatchesKey(selectors[index].Function, selectorValue, key, options))
                {
                    matches = false;
                    break;
                }

                if (key != "*")
                {
                    score += IsNumericKey(key) ? 2 : 1;
                }
            }

            if (matches && score > bestScore)
            {
                best = variant;
                bestScore = score;
            }
        }

        return best?.Pattern ?? throw new IcuFormatException("No MessageFormat 2 variant matched the selectors.");
    }

    private static bool MatchesKey(
        string? function,
        object? value,
        string key,
        IcuFormatOptions formatOptions)
    {
        CultureInfo culture = formatOptions.Culture;
        if (key == "*")
        {
            return true;
        }

        if (function is "number" or "integer" or "offset" or "percent" or "unit" or "currency")
        {
            decimal number = Mf1Formatter.ToDecimal(value);
            if (decimal.TryParse(key, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal exact))
            {
                return exact == number;
            }

            return string.Equals(key, PluralRules.Select(culture.Name, number, false), StringComparison.Ordinal);
        }

        if (function is not null)
        {
            foreach (string candidate in formatOptions.Functions.Select(function, value, culture))
            {
                if (string.Equals(candidate, key, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        string text = Convert.ToString(value, culture) ?? string.Empty;
        return string.Equals(key, text, StringComparison.Ordinal);
    }

    private static bool IsNumericKey(string key)
    {
        return decimal.TryParse(key, NumberStyles.Number, CultureInfo.InvariantCulture, out _);
    }

    private static void RenderPattern(
        Mf2Pattern pattern,
        IReadOnlyDictionary<string, object?> parameters,
        Dictionary<string, object?> locals,
        Dictionary<string, string?> functions,
        IcuFormatOptions formatOptions,
        StringBuilder builder,
        List<MessagePart>? parts)
    {
        CultureInfo culture = formatOptions.Culture;
        foreach (Mf2Node node in pattern.Nodes)
        {
            switch (node)
            {
                case Mf2Text text:
                    builder.Append(text.Text);
                    break;

                case Mf2Markup markup:
                    Flush(builder, parts);
                    parts?.Add(new MessagePart(MessagePartKind.Markup, string.Empty, name: markup.Name));
                    break;

                case Mf2ExpressionNode expression:
                    Mf2Expression value = expression.Expression;
                    string? function = value.Function;
                    if (function is null && value.Variable is not null)
                    {
                        functions.TryGetValue(value.Variable, out function);
                    }

                    Flush(builder, parts);
                    if (function is null && value.Variable is not null &&
                        !locals.ContainsKey(value.Variable) &&
                        !parameters.ContainsKey(value.Variable))
                    {
                        string missing = "{" + value.Source + "}";
                        if (parts is null)
                        {
                            builder.Append(missing);
                        }
                        else
                        {
                            parts.Add(
                                new MessagePart(MessagePartKind.Expression, missing, value.Source, value.Variable));
                        }

                        break;
                    }

                    object? resolved = Evaluate(value, parameters, locals);
                    Dictionary<string, string> resolvedOptions = ResolveOptions(value, parameters, locals, culture);
                    string formatted = FormatValue(function, resolved, resolvedOptions, formatOptions);
                    if (formatOptions.BidiIsolation && formatted.Length > 0)
                    {
                        formatted = "\u2068" + formatted + "\u2069";
                    }

                    if (parts is null)
                    {
                        builder.Append(formatted);
                    }
                    else
                    {
                        parts.Add(new MessagePart(MessagePartKind.Expression, formatted, value.Source, value.Variable));
                    }

                    break;
            }
        }
    }

    private static object? Evaluate(
        Mf2Expression expression,
        IReadOnlyDictionary<string, object?> parameters,
        Dictionary<string, object?> locals)
    {
        if (expression.Literal is not null)
        {
            return expression.Literal;
        }

        if (expression.Variable is null)
        {
            return null;
        }

        if (locals.TryGetValue(expression.Variable, out object? local))
        {
            return local;
        }

        return parameters.TryGetValue(expression.Variable, out object? value) ? value : null;
    }

    private static Dictionary<string, string> ResolveOptions(
        Mf2Expression expression,
        IReadOnlyDictionary<string, object?> parameters,
        Dictionary<string, object?> locals,
        CultureInfo culture)
    {
        var resolved = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, Mf2Value> pair in expression.Options)
        {
            string text;
            if (pair.Value.Variable is not null)
            {
                object? value = locals.TryGetValue(pair.Value.Variable, out object? local)
                    ? local
                    : parameters.TryGetValue(pair.Value.Variable, out object? parameter)
                        ? parameter
                        : null;
                text = Convert.ToString(value, culture) ?? string.Empty;
            }
            else
            {
                text = pair.Value.Literal ?? string.Empty;
            }

            resolved[pair.Key] = text;
        }

        return resolved;
    }

    private static string FormatValue(
        string? function,
        object? value,
        IReadOnlyDictionary<string, string> options,
        IcuFormatOptions formatOptions)
    {
        CultureInfo culture = formatOptions.Culture;
        if (function is null)
        {
            return value is null ? string.Empty : Convert.ToString(value, culture) ?? string.Empty;
        }

        if (!formatOptions.Functions.Contains(function))
        {
            throw new IcuFormatException("Unsupported MessageFormat 2 function ':" + function + "'.");
        }

        if (value is null)
        {
            return string.Empty;
        }

        if (formatOptions.Functions.TryFormat(function, value, options, culture, out string result))
        {
            return result;
        }

        throw new IcuFormatException("Unsupported MessageFormat 2 function ':" + function + "'.");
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

internal sealed class Mf2Message
{
    public List<Mf2Declaration> Declarations { get; } = [];

    public Mf2Pattern? Pattern { get; set; }

    public List<Mf2Expression> Selectors { get; } = [];

    public List<Mf2Variant> Variants { get; } = [];
}

internal sealed class Mf2Declaration
{
    public string? Name { get; set; }

    public Mf2Expression Expression { get; set; } = new();
}

internal sealed class Mf2Variant
{
    public List<string> Keys { get; } = [];

    public Mf2Pattern Pattern { get; set; } = new();
}

internal sealed class Mf2Pattern
{
    public List<Mf2Node> Nodes { get; } = [];
}

internal abstract class Mf2Node;

internal sealed class Mf2Text(string text) : Mf2Node
{
    public string Text { get; } = text;
}

internal sealed class Mf2ExpressionNode(Mf2Expression expression) : Mf2Node
{
    public Mf2Expression Expression { get; } = expression;
}

internal sealed class Mf2Markup(string name) : Mf2Node
{
    public string Name { get; } = name;
}

internal sealed class Mf2Expression
{
    public string? Variable { get; set; }

    public string? Function { get; set; }

    public string? Literal { get; set; }

    public string Source { get; set; } = string.Empty;

    public Dictionary<string, Mf2Value> Options { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, Mf2Value> Attributes { get; } = new(StringComparer.Ordinal);
}

internal sealed class Mf2Value
{
    public string? Literal { get; set; }

    public string? Variable { get; set; }
}

internal sealed class Mf2Parser
{
    private readonly string _text;
    private int _index;

    private Mf2Parser(string text)
    {
        _text = text;
    }

    public static Mf2Message Parse(string text)
    {
        var parser = new Mf2Parser(text);
        return parser.ParseMessage();
    }

    private Mf2Message ParseMessage()
    {
        var message = new Mf2Message();
        while (true)
        {
            SkipWhitespaceAndNewlines();
            if (_index >= _text.Length)
            {
                break;
            }

            if (_text[_index] != '.')
            {
                message.Pattern = ParsePattern();
                break;
            }

            string keyword = ReadDirective();
            switch (keyword)
            {
                case "input":
                case "local":
                    ParseDeclaration(message, keyword);
                    break;
                case "match":
                    ParseMatch(message);
                    return message;
                default:
                    throw new IcuFormatException("Unknown MessageFormat 2 directive '." + keyword + "'.", _index);
            }
        }

        return message;
    }

    private void ParseDeclaration(Mf2Message message, string keyword)
    {
        SkipWhitespace();
        if (keyword == "local")
        {
            if (_index >= _text.Length || _text[_index] != '$')
            {
                throw new IcuFormatException("Expected a variable after '.local'.", _index);
            }

            _index++;
            string name = ReadIdentifier();
            SkipWhitespace();
            if (_index >= _text.Length || _text[_index] != '=')
            {
                throw new IcuFormatException("Expected '=' in a '.local' declaration.", _index);
            }

            _index++;
            SkipWhitespace();
            Mf2Expression expression = ParseExpression();
            message.Declarations.Add(new Mf2Declaration { Name = name, Expression = expression });
            return;
        }

        Mf2Expression input = _index < _text.Length && _text[_index] == '$'
            ? ParseBareVariable()
            : ParseExpression();
        message.Declarations.Add(new Mf2Declaration { Name = input.Variable, Expression = input });
    }

    private void ParseMatch(Mf2Message message)
    {
        while (true)
        {
            SkipWhitespace();
            if (_index >= _text.Length || _text[_index] == '\n' || _text[_index] == '\r')
            {
                break;
            }

            message.Selectors.Add(_index < _text.Length && _text[_index] == '$'
                ? ParseBareVariable()
                : ParseExpression());
        }

        SkipNewline();
        while (_index < _text.Length)
        {
            SkipNewlines();
            if (_index >= _text.Length)
            {
                break;
            }

            var keys = new List<string>();
            while (true)
            {
                SkipSpaces();
                if (_index >= _text.Length)
                {
                    break;
                }

                if (_text[_index] == '*')
                {
                    keys.Add("*");
                    _index++;
                    break;
                }

                if (_text[_index] == '{' || _text[_index] == '}' || _text[_index] == '\n' || _text[_index] == '\r')
                {
                    break;
                }

                string key = ReadKey();
                if (key.Length == 0)
                {
                    break;
                }

                keys.Add(key);
            }

            SkipSpaces();
            string patternText = ReadVariantPattern();
            var variant = new Mf2Variant { Pattern = ParseInlinePattern(patternText) };
            variant.Keys.AddRange(keys);
            message.Variants.Add(variant);
        }
    }

    private string ReadVariantPattern()
    {
        if (_index + 1 < _text.Length && _text[_index] == '{' && _text[_index + 1] == '{')
        {
            int start = _index;
            _index += 2;
            while (_index + 1 < _text.Length && !(_text[_index] == '}' && _text[_index + 1] == '}'))
            {
                _index++;
            }

            if (_index + 1 >= _text.Length)
            {
                throw new IcuFormatException("Unterminated quoted pattern.", start);
            }

            _index += 2;
            int length = _index - start;
            SkipNewline();
            return _text.Substring(start, length);
        }

        var builder = new StringBuilder();
        while (_index < _text.Length && _text[_index] != '\n' && _text[_index] != '\r')
        {
            builder.Append(_text[_index]);
            _index++;
        }

        SkipNewline();
        return builder.ToString().Trim();
    }

    private static Mf2Pattern ParseInlinePattern(string text)
    {
        if (text.Length >= 4 &&
            text.StartsWith("{{", StringComparison.Ordinal) &&
            text.EndsWith("}}", StringComparison.Ordinal))
        {
            return new Mf2Pattern { Nodes = { new Mf2Text(text.Substring(2, text.Length - 4).Trim()) } };
        }

        var parser = new Mf2Parser(text);
        return parser.ParsePattern();
    }

    private Mf2Pattern ParsePattern()
    {
        var pattern = new Mf2Pattern();
        var text = new StringBuilder();
        while (_index < _text.Length)
        {
            char current = _text[_index];
            if (current == '\\' && _index + 1 < _text.Length)
            {
                char next = _text[_index + 1];
                if (next is '{' or '}' or '\\')
                {
                    text.Append(next);
                    _index += 2;
                    continue;
                }
            }

            if (current == '{')
            {
                if (_index + 1 < _text.Length && _text[_index + 1] == '{')
                {
                    Flush(pattern, text);
                    pattern.Nodes.Add(new Mf2Text(ReadQuotedLiteral()));
                    continue;
                }

                Flush(pattern, text);
                pattern.Nodes.Add(ParsePlaceholder());
                continue;
            }

            text.Append(current);
            _index++;
        }

        Flush(pattern, text);
        return pattern;
    }

    private string ReadQuotedLiteral()
    {
        _index += 2;
        var builder = new StringBuilder();
        while (_index < _text.Length)
        {
            if (_text[_index] == '}' && _index + 1 < _text.Length && _text[_index + 1] == '}')
            {
                _index += 2;
                return builder.ToString();
            }

            builder.Append(_text[_index]);
            _index++;
        }

        throw new IcuFormatException("Unterminated quoted literal.", _index);
    }

    private Mf2Node ParsePlaceholder()
    {
        int start = _index;
        _index++;
        int contentStart = _index;
        while (_index < _text.Length && _text[_index] != '}')
        {
            _index++;
        }

        if (_index >= _text.Length)
        {
            throw new IcuFormatException("Unterminated expression.", start);
        }

        string content = _text.Substring(contentStart, _index - contentStart);
        _index++;
        string trimmed = content.Trim();
        if (trimmed.StartsWith("#", StringComparison.Ordinal))
        {
            string name = trimmed.Substring(1).Trim();
            if (name.EndsWith("/", StringComparison.Ordinal))
            {
                name = name.Substring(0, name.Length - 1).Trim();
            }

            int space = name.IndexOfAny([' ', '\t']);
            if (space > 0)
            {
                name = name.Substring(0, space);
            }

            return new Mf2Markup(name);
        }

        if (trimmed.StartsWith("/", StringComparison.Ordinal))
        {
            return new Mf2Markup(trimmed.Substring(1).Trim());
        }

        return new Mf2ExpressionNode(ParseExpressionContent(trimmed));
    }

    private Mf2Expression ParseBareVariable()
    {
        int start = _index;
        _index++;
        string name = ReadIdentifier();
        var expression = new Mf2Expression
        {
            Variable = name,
            Source = _text.Substring(start, _index - start)
        };
        SkipWhitespace();
        if (_index < _text.Length && _text[_index] == ':')
        {
            _index++;
            expression.Function = ReadIdentifier();
        }

        return expression;
    }

    private Mf2Expression ParseExpression()
    {
        SkipWhitespace();
        if (_index >= _text.Length || _text[_index] != '{')
        {
            throw new IcuFormatException("Expected an expression.", _index);
        }

        _index++;
        int start = _index;
        while (_index < _text.Length && _text[_index] != '}')
        {
            _index++;
        }

        if (_index >= _text.Length)
        {
            throw new IcuFormatException("Unterminated expression.", start);
        }

        string content = _text.Substring(start, _index - start);
        _index++;
        return ParseExpressionContent(content.Trim());
    }

    private static Mf2Expression ParseExpressionContent(string content)
    {
        var expression = new Mf2Expression { Source = content };
        if (content.Length == 0)
        {
            return expression;
        }

        int cursor = 0;
        if (content[0] == '$')
        {
            cursor = 1;
            int start = cursor;
            while (cursor < content.Length && IsIdentifierChar(content[cursor]))
            {
                cursor++;
            }

            expression.Variable = content.Substring(start, cursor - start);
        }
        else if (content[0] == ':')
        {
            cursor = 1;
            int start = cursor;
            while (cursor < content.Length && IsIdentifierChar(content[cursor]))
            {
                cursor++;
            }

            expression.Function = content.Substring(start, cursor - start);
        }
        else if (content[0] == '|')
        {
            int end = content.IndexOf('|', 1);
            if (end > 0)
            {
                expression.Literal = UnescapeLiteral(content.Substring(1, end - 1));
                cursor = end + 1;
            }
        }
        else
        {
            while (cursor < content.Length && !char.IsWhiteSpace(content[cursor]))
            {
                cursor++;
            }

            expression.Literal = content.Substring(0, cursor);
        }

        while (true)
        {
            while (cursor < content.Length && char.IsWhiteSpace(content[cursor]))
            {
                cursor++;
            }

            if (cursor >= content.Length)
            {
                break;
            }

            if (content[cursor] == ':' && expression.Function is null)
            {
                cursor++;
                int functionStart = cursor;
                while (cursor < content.Length && IsIdentifierChar(content[cursor]))
                {
                    cursor++;
                }

                expression.Function = content.Substring(functionStart, cursor - functionStart);
                continue;
            }

            bool attribute = content[cursor] == '@';
            if (attribute)
            {
                cursor++;
            }

            int nameStart = cursor;
            while (cursor < content.Length && IsIdentifierChar(content[cursor]))
            {
                cursor++;
            }

            if (cursor == nameStart)
            {
                cursor++;
                continue;
            }

            string name = content.Substring(nameStart, cursor - nameStart);
            while (cursor < content.Length && char.IsWhiteSpace(content[cursor]))
            {
                cursor++;
            }

            Mf2Value value = new();
            if (cursor < content.Length && content[cursor] == '=')
            {
                cursor++;
                while (cursor < content.Length && char.IsWhiteSpace(content[cursor]))
                {
                    cursor++;
                }

                value = ParseValue(content, ref cursor);
            }

            if (attribute)
            {
                expression.Attributes[name] = value;
            }
            else
            {
                expression.Options[name] = value;
            }
        }

        return expression;
    }

    private static Mf2Value ParseValue(string content, ref int cursor)
    {
        var value = new Mf2Value();
        if (cursor >= content.Length)
        {
            value.Literal = string.Empty;
            return value;
        }

        if (content[cursor] == '|')
        {
            int end = content.IndexOf('|', cursor + 1);
            if (end < 0)
            {
                throw new IcuFormatException("Unterminated quoted option value.");
            }

            value.Literal = UnescapeLiteral(content.Substring(cursor + 1, end - cursor - 1));
            cursor = end + 1;
            return value;
        }

        if (content[cursor] == '$')
        {
            cursor++;
            int start = cursor;
            while (cursor < content.Length && IsIdentifierChar(content[cursor]))
            {
                cursor++;
            }

            value.Variable = content.Substring(start, cursor - start);
            return value;
        }

        int valueStart = cursor;
        while (cursor < content.Length && !char.IsWhiteSpace(content[cursor]))
        {
            cursor++;
        }

        value.Literal = content.Substring(valueStart, cursor - valueStart);
        return value;
    }

    private static string UnescapeLiteral(string value)
    {
        return value.Replace("\\|", "|").Replace("\\\\", "\\");
    }

    private string ReadDirective()
    {
        _index++;
        int start = _index;
        while (_index < _text.Length && char.IsLetter(_text[_index]))
        {
            _index++;
        }

        return _text.Substring(start, _index - start);
    }

    private string ReadIdentifier()
    {
        int start = _index;
        while (_index < _text.Length && IsIdentifierChar(_text[_index]))
        {
            _index++;
        }

        if (_index == start)
        {
            throw new IcuFormatException("Expected an identifier.", _index);
        }

        return _text.Substring(start, _index - start);
    }

    private string ReadKey()
    {
        int start = _index;
        while (_index < _text.Length && !char.IsWhiteSpace(_text[_index]) && _text[_index] != '{' &&
               _text[_index] != '}' && _text[_index] != '|')
        {
            _index++;
        }

        return _text.Substring(start, _index - start);
    }

    private static bool IsIdentifierChar(char value)
    {
        return char.IsLetterOrDigit(value) || value is '_' or '-' or '.';
    }

    private void SkipWhitespace()
    {
        while (_index < _text.Length && (_text[_index] == ' ' || _text[_index] == '\t'))
        {
            _index++;
        }
    }

    private void SkipSpaces()
    {
        SkipWhitespace();
    }

    private void SkipWhitespaceAndNewlines()
    {
        while (_index < _text.Length && char.IsWhiteSpace(_text[_index]))
        {
            _index++;
        }
    }

    private void SkipNewline()
    {
        if (_index < _text.Length && _text[_index] == '\r')
        {
            _index++;
        }

        if (_index < _text.Length && _text[_index] == '\n')
        {
            _index++;
        }
    }

    private void SkipNewlines()
    {
        while (_index < _text.Length &&
               (_text[_index] == '\n' || _text[_index] == '\r' || _text[_index] == ' ' || _text[_index] == '\t'))
        {
            _index++;
        }
    }

    private static void Flush(Mf2Pattern pattern, StringBuilder text)
    {
        if (text.Length == 0)
        {
            return;
        }

        pattern.Nodes.Add(new Mf2Text(text.ToString()));
        text.Clear();
    }
}
