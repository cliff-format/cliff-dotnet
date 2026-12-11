using System.Text;

namespace CliffFormat;

/// <summary>
///     Estimates the maximum rendered width of an ICU MessageFormat string.
/// </summary>
/// <remarks>
///     Width is checked against the longest rendered variant, not against the
///     message syntax. A placeholder uses its representative argument value when
///     one is supplied; otherwise it occupies one cell. This is the documented
///     rule for <c>max-width</c> checks.
/// </remarks>
internal static class CliffIcuWidth
{
    public static int MaxCells(
        string text,
        IReadOnlyDictionary<string, string>? arguments = null)
    {
        if (text.IndexOf('{') < 0)
        {
            return CliffDisplayWidth.Cells(text);
        }

        if (LooksLikeMf2(text))
        {
            return Mf2Cells(text, arguments);
        }

        return Mf1Sequence(text, 0, text.Length, arguments, null);
    }

    private static bool LooksLikeMf2(string text)
    {
        return text.IndexOf("{{", StringComparison.Ordinal) >= 0 ||
               text.IndexOf(".match", StringComparison.Ordinal) >= 0 ||
               text.IndexOf(".input", StringComparison.Ordinal) >= 0 ||
               text.IndexOf(".local", StringComparison.Ordinal) >= 0;
    }

    private static int Mf2Cells(
        string text,
        IReadOnlyDictionary<string, string>? arguments)
    {
        int match = text.IndexOf(".match", StringComparison.Ordinal);
        if (match < 0)
        {
            return Mf1Sequence(text, 0, text.Length, arguments, null);
        }

        int maximum = 0;
        int index = match + ".match".Length;
        while (index < text.Length)
        {
            int open = text.IndexOf("{{", index, StringComparison.Ordinal);
            if (open < 0)
            {
                break;
            }

            int close = FindDoubleBraceClose(text, open + 2);
            if (close < 0)
            {
                break;
            }

            maximum = Math.Max(
                maximum,
                Mf1Sequence(text, open + 2, close, arguments, null));
            index = close + 2;
        }

        return maximum > 0
            ? maximum
            : Mf1Sequence(text, 0, text.Length, arguments, null);
    }

    private static int FindDoubleBraceClose(string text, int start)
    {
        for (int index = start; index + 1 < text.Length; index++)
        {
            if (text[index] == '\\')
            {
                index++;
                continue;
            }

            if (text[index] == '}' && text[index + 1] == '}')
            {
                return index;
            }
        }

        return -1;
    }

    private static int Mf1Sequence(
        string text,
        int start,
        int end,
        IReadOnlyDictionary<string, string>? arguments,
        string? pluralNumber)
    {
        int total = 0;
        int index = start;
        var literal = new StringBuilder();

        while (index < end)
        {
            char character = text[index];
            if (character == '\\')
            {
                if (index + 1 < end)
                {
                    literal.Append(text[index + 1]);
                    index += 2;
                }
                else
                {
                    literal.Append(character);
                    index++;
                }

                continue;
            }

            if (character == '#' && pluralNumber is not null)
            {
                literal.Append(pluralNumber);
                index++;
                continue;
            }

            if (character != '{')
            {
                literal.Append(character);
                index++;
                continue;
            }

            int close = FindMatchingBrace(text, index, end);
            if (close < 0)
            {
                literal.Append(character);
                index++;
                continue;
            }

            total += FlushLiteral(literal);
            total += Mf1Expression(
                text.Substring(index + 1, close - index - 1),
                arguments);
            index = close + 1;
        }

        total += FlushLiteral(literal);
        return total;
    }

    private static int FlushLiteral(StringBuilder literal)
    {
        if (literal.Length == 0)
        {
            return 0;
        }

        int cells = CliffDisplayWidth.Cells(literal.ToString());
        literal.Clear();
        return cells;
    }

    private static int Mf1Expression(
        string content,
        IReadOnlyDictionary<string, string>? arguments)
    {
        List<string> parts = SplitTopLevel(content, ',');
        string argumentName = parts[0].Trim();
        if (parts.Count < 2)
        {
            return RepresentativeCells(argumentName, arguments);
        }

        string type = parts[1].Trim().ToLowerInvariant();
        if (type is not ("plural" or "selectordinal" or "select" or "choice"))
        {
            return RepresentativeCells(argumentName, arguments);
        }

        if (parts.Count < 3)
        {
            return 1;
        }

        string branchesText = string.Join(",", parts.Skip(2));
        string? numberValue = type is "plural" or "selectordinal"
            ? RepresentativeValue(argumentName, arguments)
            : null;
        List<int> branches = ParseBranches(branchesText, arguments, numberValue);
        return branches.Count == 0 ? 1 : branches.Max();
    }

    private static List<int> ParseBranches(
        string text,
        IReadOnlyDictionary<string, string>? arguments,
        string? pluralNumber)
    {
        var widths = new List<int>();
        int index = 0;
        while (index < text.Length)
        {
            while (index < text.Length && char.IsWhiteSpace(text[index]))
            {
                index++;
            }

            if (index >= text.Length)
            {
                break;
            }

            if (index < text.Length && text[index] == '{')
            {
                int close = FindMatchingBrace(text, index, text.Length);
                if (close < 0)
                {
                    break;
                }

                widths.Add(Mf1Sequence(
                    text,
                    index + 1,
                    close,
                    arguments,
                    pluralNumber));
                index = close + 1;
                continue;
            }

            int selectorStart = index;
            while (index < text.Length && !char.IsWhiteSpace(text[index]) && text[index] != '{')
            {
                index++;
            }

            string selector = text.Substring(selectorStart, index - selectorStart);
            while (index < text.Length && char.IsWhiteSpace(text[index]))
            {
                index++;
            }

            if (index < text.Length && text[index] == '{')
            {
                int close = FindMatchingBrace(text, index, text.Length);
                if (close < 0)
                {
                    break;
                }

                widths.Add(Mf1Sequence(
                    text,
                    index + 1,
                    close,
                    arguments,
                    pluralNumber));
                index = close + 1;
            }
            else if (selector.IndexOf("offset:", StringComparison.OrdinalIgnoreCase) >= 0)
            {
            }
            else
            {
                break;
            }
        }

        return widths;
    }

    private static int RepresentativeCells(
        string argumentName,
        IReadOnlyDictionary<string, string>? arguments)
    {
        string? value = RepresentativeValue(argumentName, arguments);
        return value is null ? 1 : CliffDisplayWidth.Cells(value);
    }

    private static string? RepresentativeValue(
        string argumentName,
        IReadOnlyDictionary<string, string>? arguments)
    {
        if (arguments is null || arguments.Count == 0)
        {
            return null;
        }

        string name = argumentName.Trim();
        if (name.StartsWith('$'))
        {
            name = name[1..];
        }

        return arguments.TryGetValue(name, out string? value) ? value : null;
    }

    private static int FindMatchingBrace(string text, int open, int end)
    {
        int depth = 0;
        for (int index = open; index < end; index++)
        {
            if (text[index] == '\\')
            {
                index++;
                continue;
            }

            if (text[index] == '{')
            {
                depth++;
            }
            else if (text[index] == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return index;
                }
            }
        }

        return -1;
    }

    private static List<string> SplitTopLevel(string text, char separator)
    {
        var parts = new List<string>();
        int depth = 0;
        int start = 0;
        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (character == '\\')
            {
                index++;
                continue;
            }

            if (character == '{')
            {
                depth++;
            }
            else if (character == '}')
            {
                depth--;
            }
            else if (character == separator && depth == 0)
            {
                parts.Add(text[start..index]);
                start = index + 1;
            }
        }

        parts.Add(text[start..]);
        return parts;
    }
}
