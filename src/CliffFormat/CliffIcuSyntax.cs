using System.Text.RegularExpressions;

namespace CliffFormat;

/// <summary>
///     Checks the structural parts of an ICU MessageFormat string.
/// </summary>
internal static class CliffIcuSyntax
{
    private static readonly HashSet<string> PluralSelectors = new(StringComparer.Ordinal)
    {
        "zero",
        "one",
        "two",
        "few",
        "many",
        "other"
    };

    private static readonly HashSet<string> FormatterTypes = new(StringComparer.Ordinal)
    {
        "number",
        "date",
        "time",
        "duration",
        "spellout",
        "ordinal",
        "compact",
        "skeleton",
        "currency",
        "percent"
    };

    public static string? FindError(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (LooksLikeMf2(text))
        {
            return ValidateMf2(text);
        }

        return ValidateMf1Sequence(text, 0, text.Length);
    }

    private const string MfName = @"(?:[^\W\d]|[^\x00-\x7f])[\w.\-\u0080-\uffff]*";
    private const string MfId = MfName + "(?::" + MfName + ")?";
    private const string MfLiteral = "(?:" + MfName + @"|-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[Ee][+-]?[0-9]+)?|\|[^|]*\|)";
    private const string MfValue = @"(?:\$" + MfName + "|" + MfLiteral + ")";
    private static readonly Regex MfHead = new("^([#/:])(" + MfId + ")|^(" + MfValue + @")(?:\s+:(" + MfId + "))?");
    private static readonly Regex MfProperty = new(@"\G\s+(@?)(" + MfId + @")(?:\s*=\s*(" + MfValue + "))?");

    private static string? ExpressionError(string expr)
    {
        expr = expr.Trim();
        Match head = MfHead.Match(expr);
        if (!head.Success)
        {
            return "message.syntax";
        }

        var options = new HashSet<string>(StringComparer.Ordinal);
        int pos = head.Length;
        bool attributes = false;
        while (pos < expr.Length)
        {
            if (head.Groups[1].Value == "#" && expr[pos..].Trim() == "/")
            {
                return null;
            }

            Match prop = MfProperty.Match(expr, pos);
            if (!prop.Success)
            {
                return "message.syntax";
            }

            if (prop.Groups[1].Length > 0)
            {
                attributes = true;
                if (prop.Groups[3].Value.StartsWith('$'))
                {
                    return "message.syntax";
                }
            }
            else if (attributes || !prop.Groups[3].Success || !(head.Groups[1].Success || head.Groups[4].Success))
            {
                return "message.syntax";
            }
            else if (!options.Add(prop.Groups[2].Value))
            {
                return "message.model";
            }

            pos += prop.Length;
        }
        return null;
    }

    internal static string? CheckDeclared(string format, string text)
    {
        if (format == "plain")
        {
            return null;
        }

        if (format == "mf1")
        {
            string pattern = Regex.Replace(text, @"''|'(?=[{}#|])(?:''|[^'])*(?:'|$)", "q").Replace('\\', '_');
            int nesting = 0;
            foreach (char c in pattern)
            {
                if (c == '{' && ++nesting > 128)
                {
                    return "incomplete";
                }

                if (c == '}' && nesting > 0)
                {
                    nesting--;
                }
            }
            string? error = ValidateMf1Sequence(pattern, 0, pattern.Length, true);
            if (error is null)
            {
                return null;
            }

            return error.StartsWith("unknown ICU argument type", StringComparison.Ordinal) ? "message.model" : "message.syntax";
        }

        string normalized = Regex.Replace(text, @"\\[\\{}|]", "_").Normalize();
        if (normalized.Contains('\\'))
        {
            return "message.syntax";
        }

        int depth = 0;
        foreach (char c in normalized)
        {
            if (c == '{')
            {
                depth++;
            }

            if (c == '}' && --depth < 0)
            {
                return "message.syntax";
            }
        }
        if (depth != 0 || Regex.IsMatch(normalized, @"\{\s*\}"))
        {
            return "message.syntax";
        }

        bool complex = normalized.TrimStart().StartsWith('.');
        if (complex && (!normalized.Contains("{{", StringComparison.Ordinal) ||
            !Regex.IsMatch(normalized, @"^\s*\.(?:input|local|match)\s")))
        {
            return "message.syntax";
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(normalized, @"\.(?:input\s*\{|local)\s*\$([\w-]+)"))
        {
            if (!names.Add(m.Groups[1].Value))
            {
                return "message.model";
            }
        }
        string expressions = normalized;
        if (complex || normalized.TrimStart().StartsWith("{{", StringComparison.Ordinal))
        {
            if (!normalized.TrimEnd().EndsWith("}}", StringComparison.Ordinal))
            {
                return "message.syntax";
            }

            expressions = normalized.Replace("{{", " ").Replace("}}", " ");
        }
        foreach (Match expr in Regex.Matches(expressions, @"\{([^{}]*)\}"))
        {
            if (ExpressionError(expr.Groups[1].Value) is { } error)
            {
                return error;
            }
        }
        int start = normalized.IndexOf(".match", StringComparison.Ordinal);
        if (complex && start >= 0)
        {
            string tail = normalized[(start + 6)..];
            Match selectors = Regex.Match(tail, @"^(?:\s+\$[\w-]+)+");
            if (!selectors.Success)
            {
                return "message.syntax";
            }

            string[] args = Regex.Split(selectors.Value.Trim(), @"\s+");
            if (args.Any(a => !names.Contains(a[1..])))
            {
                return "message.model";
            }

            var keys = new HashSet<string>(StringComparer.Ordinal);
            bool fallback = false;
            foreach (Match row in Regex.Matches(tail[selectors.Length..], @"(?:^|\}\})([^{}]*)\{\{"))
            {
                string[] parts = Regex.Split(row.Groups[1].Value.Trim(), @"\s+");
                if (parts.Length != args.Length || !keys.Add(string.Join(" ", parts)))
                {
                    return "message.model";
                }

                fallback |= parts.All(part => part == "*");
            }
            if (!fallback)
            {
                return "message.model";
            }
        }
        return null;
    }

    private static bool LooksLikeMf2(string text)
    {
        return text.IndexOf("{{", StringComparison.Ordinal) >= 0 ||
               text.IndexOf(".match", StringComparison.Ordinal) >= 0 ||
               text.IndexOf(".input", StringComparison.Ordinal) >= 0 ||
               text.IndexOf(".local", StringComparison.Ordinal) >= 0;
    }

    private static string? ValidateMf2(string text)
    {
        int match = text.IndexOf(".match", StringComparison.Ordinal);
        if (match >= 0)
        {
            int index = match + ".match".Length;
            bool hasPattern = false;
            bool hasFallback = false;
            while (index < text.Length)
            {
                int open = text.IndexOf("{{", index, StringComparison.Ordinal);
                if (open < 0)
                {
                    break;
                }

                hasPattern = true;
                for (int probe = index; probe < open; probe++)
                {
                    if (text[probe] == '*')
                    {
                        hasFallback = true;
                        break;
                    }
                }

                int close = FindDoubleBraceClose(text, open + 2);
                if (close < 0)
                {
                    return "unclosed MF2 pattern";
                }

                string? error = ValidateMf1Sequence(text, open + 2, close);
                if (error is not null)
                {
                    return error;
                }

                index = close + 2;
            }

            if (!hasPattern)
            {
                return ".match has no pattern";
            }

            if (!hasFallback)
            {
                for (int probe = index; probe < text.Length; probe++)
                {
                    if (text[probe] == '*')
                    {
                        hasFallback = true;
                        break;
                    }
                }
            }

            if (!hasFallback)
            {
                return ".match has no '*' fallback";
            }

            return null;
        }

        return ValidateDoubleBracePatterns(text);
    }

    private static string? ValidateDoubleBracePatterns(string text)
    {
        int index = 0;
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
                return "unclosed MF2 pattern";
            }

            string? error = ValidateMf1Sequence(text, open + 2, close);
            if (error is not null)
            {
                return error;
            }

            index = close + 2;
        }

        return ValidateMf1Sequence(text, 0, text.Length);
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

    private static string? ValidateMf1Sequence(string text, int start, int end, bool declared = false)
    {
        int index = start;
        while (index < end)
        {
            if (text[index] == '\\')
            {
                index += 2;
                continue;
            }

            if (text[index] != '{')
            {
                index++;
                continue;
            }

            int close = FindMatchingBrace(text, index, end);
            if (close < 0)
            {
                return "unclosed ICU placeholder";
            }

            string? error = ValidateMf1Expression(
                text.Substring(index + 1, close - index - 1), declared);
            if (error is not null)
            {
                return error;
            }

            index = close + 1;
        }

        return null;
    }

    private static string? ValidateMf1Expression(string content, bool declared)
    {
        if (content.Trim().Length == 0)
        {
            return "empty ICU placeholder";
        }

        List<string> parts = SplitTopLevel(content, ',');
        string argument = parts[0].Trim();
        if (argument.Length == 0)
        {
            return "ICU placeholder has no argument";
        }

        if (declared && Regex.IsMatch(argument, @"[\s{}\[\]:$!#,|]|^0[0-9]+$"))
        {
            return "invalid ICU argument name";
        }

        if (parts.Count == 1)
        {
            return null;
        }

        string type = parts[1].Trim();
        if (declared)
        {
            type = type.ToLowerInvariant();
        }

        if (type.Length == 0)
        {
            return "ICU placeholder has no type";
        }

        if (type == "choice")
        {
            if (declared)
            {
                foreach (string option in SplitTopLevel(string.Join(",", parts.Skip(2)), '|'))
                {
                    var match = Regex.Match(option, @"^\s*[+-]?(?:∞|(?:[0-9]+\.?[0-9]*|\.[0-9]+)(?:[eE][+-]?[0-9]+)?)\s*[#<≤]");
                    if (!match.Success)
                    {
                        return "invalid choice branch";
                    }

                    string? error = ValidateMf1Sequence(option, match.Length, option.Length, true);
                    if (error is not null)
                    {
                        return error;
                    }
                }
            }
            return null;
        }

        if (type is "plural" or "selectordinal" or "select")
        {
            if (parts.Count < 3)
            {
                return $"{type} has no branches";
            }

            string branches = string.Join(",", parts.Skip(2));
            return ValidateBranches(branches, type, declared);
        }

        if (!FormatterTypes.Contains(type) || (declared && type is "compact" or "skeleton" or "currency" or "percent"))
        {
            return $"unknown ICU argument type '{type}'";
        }

        return null;
    }

    private static string? ValidateBranches(string text, string type, bool declared)
    {
        int index = 0;
        bool hasBranch = false;
        bool hasOther = false;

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

            if (text[index] == '{')
            {
                return "ICU branch has no selector";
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

            if (index >= text.Length || text[index] != '{')
            {
                if (selector.IndexOf("offset:", StringComparison.OrdinalIgnoreCase) == 0)
                {
                    continue;
                }

                return "ICU branch has no body";
            }

            int close = FindMatchingBrace(text, index, text.Length);
            if (close < 0)
            {
                return "unclosed ICU branch";
            }

            if (!IsValidSelector(selector, type) &&
                !(declared && Regex.IsMatch(selector, @"^(?:[\w-]+|=[+-]?[0-9]+(?:\.[0-9]+)?)$")))
            {
                return $"unknown {type} selector '{selector}'";
            }

            hasBranch = true;
            if (selector == "other")
            {
                hasOther = true;
            }

            string? error = ValidateMf1Sequence(text, index + 1, close, declared);
            if (error is not null)
            {
                return error;
            }

            index = close + 1;
        }

        if (!hasBranch)
        {
            return $"{type} has no branches";
        }

        if (!hasOther)
        {
            return $"{type} has no 'other' branch";
        }

        return null;
    }

    private static bool IsValidSelector(string selector, string type)
    {
        if (selector == "other")
        {
            return true;
        }

        if (type is "plural" or "selectordinal")
        {
            if (selector.Length > 1 && selector[0] == '=')
            {
                return selector[1..].All(character => character is >= '0' and <= '9');
            }

            return PluralSelectors.Contains(selector);
        }

        return selector.Length > 0;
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
