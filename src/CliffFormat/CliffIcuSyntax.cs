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
        "other",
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
        "percent",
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

    private static string? ValidateMf1Sequence(string text, int start, int end)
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
                text.Substring(index + 1, close - index - 1));
            if (error is not null)
            {
                return error;
            }

            index = close + 1;
        }

        return null;
    }

    private static string? ValidateMf1Expression(string content)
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

        if (parts.Count == 1)
        {
            return null;
        }

        string type = parts[1].Trim();
        if (type.Length == 0)
        {
            return "ICU placeholder has no type";
        }

        if (type == "choice")
        {
            return null;
        }

        if (type is "plural" or "selectordinal" or "select")
        {
            if (parts.Count < 3)
            {
                return $"{type} has no branches";
            }

            string branches = string.Join(",", parts.Skip(2));
            return ValidateBranches(branches, type);
        }

        if (!FormatterTypes.Contains(type))
        {
            return $"unknown ICU argument type '{type}'";
        }

        return null;
    }

    private static string? ValidateBranches(string text, string type)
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

            if (!IsValidSelector(selector, type))
            {
                return $"unknown {type} selector '{selector}'";
            }

            hasBranch = true;
            if (selector == "other")
            {
                hasOther = true;
            }

            string? error = ValidateMf1Sequence(text, index + 1, close);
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
