namespace CliffFormat;

internal static class CliffPlaceholders
{
    public static HashSet<string> Extract(string? text)
    {
        var placeholders = new HashSet<string>(StringComparer.Ordinal);
        if (text is null || text.Length == 0)
        {
            return placeholders;
        }

        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (character == '\\')
            {
                index++;
                continue;
            }

            if (character != '{')
            {
                continue;
            }

            if (index + 1 < text.Length && text[index + 1] == '{')
            {
                index++;
                continue;
            }

            int depth = 0;
            int end = -1;
            for (int probe = index; probe < text.Length; probe++)
            {
                if (text[probe] == '\\')
                {
                    probe++;
                    continue;
                }

                if (text[probe] == '{')
                {
                    depth++;
                }
                else if (text[probe] == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        end = probe;
                        break;
                    }
                }
            }

            if (end < 0)
            {
                break;
            }

            AddPlaceholder(text[(index + 1)..end], placeholders);
            index = end;
        }

        return placeholders;
    }

    private static void AddPlaceholder(string content, HashSet<string> placeholders)
    {
        string token = content.Trim();
        if (token.StartsWith('$'))
        {
            token = token[1..];
        }

        int separator = token.IndexOfAny([',', ':', '}', ' ', '\t']);
        if (separator >= 0)
        {
            token = token[..separator];
        }

        if (token.Length > 0 && token.All(character =>
                char.IsLetterOrDigit(character) || character is '_' or '-'))
        {
            placeholders.Add(token);
        }
    }
}
