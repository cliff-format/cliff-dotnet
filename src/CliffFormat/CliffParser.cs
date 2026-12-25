using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CliffFormat;

internal static partial class CliffParser
{
    private static readonly Regex VersionPattern = new(
        "^[ \\t]*CLIFF (1\\.0|1\\.1|1\\.2)[ \\t]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex UnsupportedVersionPattern = new(
        "^[ \\t]*CLIFF\\s+(\\S+)[ \\t]*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex SectionPattern = new(
        "^[ \\t]*\\[([^\\[\\]]*)\\][ \\t]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex EntryPattern = new(
        "^[ \\t]*<([^<>]*)>[ \\t]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly HashSet<string> HeaderKeys = new(StringComparer.Ordinal)
    {
        "namespace",
        "clan",
        "source-language",
        "target-language",
        "version",
        "variant",
        "title",
        "info",
        "standard",
        "dependency"
    };

    private static readonly HashSet<string> GroupKeys = new(StringComparer.Ordinal)
    {
        "context",
        "type",
        "emotion",
        "max-width"
    };

    private static readonly HashSet<string> EntryKeys = new(StringComparer.Ordinal)
    {
        "source",
        "target",
        "type",
        "emotion",
        "status",
        "context",
        "max-width",
        "reference",
        "reviewer"
    };

    private static readonly HashSet<string> StringKeys = new(StringComparer.Ordinal)
    {
        "version",
        "title",
        "info",
        "standard",
        "source",
        "target",
        "context",
        "reviewer"
    };

    private static readonly HashSet<string> ListKeys = new(StringComparer.Ordinal)
    {
        "emotion",
        "dependency",
        "reference"
    };

    private static readonly HashSet<string> NameKeys = new(StringComparer.Ordinal)
    {
        "namespace",
        "clan"
    };

    private static readonly HashSet<string> LanguageKeys = new(StringComparer.Ordinal)
    {
        "source-language",
        "target-language"
    };

    private static readonly HashSet<string> IntegerKeys = new(StringComparer.Ordinal)
    {
        "max-width"
    };

    private static readonly HashSet<string> TagKeys = new(StringComparer.Ordinal)
    {
        "variant",
        "type",
        "status"
    };

    public static CliffDocument Parse(string text, CliffParseOptions options)
    {
        Guard.NotNull(text, nameof(text));
        Guard.NotNull(options, nameof(options));

        if (options.MaxDocumentBytes > 0)
        {
            int bytes = Encoding.UTF8.GetByteCount(text);
            if (bytes > options.MaxDocumentBytes)
            {
                throw new CliffFormatException(
                    $"The document is {bytes} bytes, exceeding the {options.MaxDocumentBytes} byte limit.",
                    1,
                    code: CliffDiagnosticCodes.LimitExceeded);
            }
        }

        List<string> lines = NormalizeLines(text, options);
        var document = new CliffDocument { SourceText = text };
        if (options.Tolerant)
        {
            int first = lines.FindIndex(row => !IsIgnorable(row) && row.Trim(' ', '\t') is not ("," or ";"));
            string spelling = first < 0 ? "" : StripTerminator(lines[first], first + 1).Trim(' ', '\t');
            if (spelling is not ("CLIFF 1.2" or "CLIFF 1.2.0" or "cliff 1.2"))
            {
                CliffDocument legacy = ParseTolerantCore(text, options);
                CheckLegacyNames(legacy);
                return legacy;
            }
            if (spelling != "CLIFF 1.2")
            {
                document.Repairs.Add(new CliffRepair(first + 1, "version", "Corrected version.", spelling, "CLIFF 1.2"));
                lines[first] = "CLIFF 1.2";
            }
        }
        CliffHeader header = document.Header;
        var seenHeader = new HashSet<string>(StringComparer.Ordinal);
        var seenGroup = new HashSet<string>(StringComparer.Ordinal);
        var seenEntry = new HashSet<string>(StringComparer.Ordinal);

        bool seenVersion = false;
        CliffGroup? currentGroup = null;
        CliffEntry? currentEntry = null;
        object? lastContainer = null;
        string? lastKey = null;
        int entryCount = 0;

        for (int index = 0; index < lines.Count; index++)
        {
            int lineNumber = index + 1;
            string raw = lines[index];
            string line = raw.TrimStart(' ', '\t').StartsWith('#') ? "" : StripTerminator(raw, lineNumber);
            bool modern = document.SpecVersion == CliffVersion.V1_2;
            if ((document.SpecVersion == CliffVersion.V1_0 || line.Trim(' ', '\t') == "CLIFF 1.0") &&
                (raw.TrimEnd(' ', '\t').EndsWith(',') || raw.TrimEnd(' ', '\t').EndsWith(';')) && !raw.TrimStart(' ', '\t').StartsWith('#'))
            {
                throw Error("CLIFF 1.0 forbids terminators.", lineNumber, raw);
            }

            if (IsIgnorable(line))
            {
                lastContainer = null;
                lastKey = null;
                continue;
            }

            if (!seenVersion)
            {
                Match versionMatch = VersionPattern.Match(line);
                if (versionMatch.Success)
                {
                    document.SpecVersion = CliffVersion.Parse(versionMatch.Groups[1].Value);
                    if (document.SpecVersion == CliffVersion.V1_2 && line.Trim(' ', '\t') != "CLIFF 1.2")
                    {
                        throw Error("Invalid version line.", lineNumber, raw);
                    }
                    seenVersion = true;
                    continue;
                }

                Match unsupported = UnsupportedVersionPattern.Match(line);
                if (unsupported.Success)
                {
                    throw Error(
                        $"Unsupported CLIFF version '{unsupported.Groups[1].Value}'; this implementation supports 1.0, 1.1 and 1.2.",
                        lineNumber,
                        raw,
                        CliffDiagnosticCodes.UnsupportedVersion);
                }

                throw Error(
                    "A supported CLIFF version line must be the first non-blank, non-comment line.",
                    lineNumber,
                    raw);
            }

            Match sectionMatch = SectionPattern.Match(line);
            if (sectionMatch.Success)
            {
                string groupPath = sectionMatch.Groups[1].Value;
                int segmentCount = groupPath.Split('.').Length;
                if (options.MaxGroupPathSegments > 0 && segmentCount > options.MaxGroupPathSegments)
                {
                    throw Error(
                        $"The group path has {segmentCount} segments, exceeding the {options.MaxGroupPathSegments} segment limit.",
                        lineNumber,
                        raw,
                        CliffDiagnosticCodes.LimitExceeded);
                }

                if (IsValidGroupPath(groupPath, options))
                {
                    currentGroup = new CliffGroup { Path = groupPath, Line = lineNumber };
                    document.Groups.Add(currentGroup);
                    currentEntry = null;
                    seenGroup = new HashSet<string>(StringComparer.Ordinal);
                    seenEntry = new HashSet<string>(StringComparer.Ordinal);
                    lastContainer = null;
                    lastKey = null;
                    continue;
                }

                if (lastContainer is null || lastKey is null || (!ListKeys.Contains(lastKey) && !(modern && lastKey.StartsWith("x-", StringComparison.Ordinal))))
                {
                    throw Error(
                        $"Invalid group path '[{groupPath}]'; segments must be names (A-Z a-z 0-9 _ -).",
                        lineNumber,
                        raw,
                        CliffDiagnosticCodes.InvalidName);
                }
            }

            Match entryMatch = EntryPattern.Match(line);
            if (entryMatch.Success)
            {
                if (currentGroup is null)
                {
                    throw Error("An entry is declared before any [group] section.", lineNumber, raw);
                }

                string entryId = entryMatch.Groups[1].Value;
                if (!CliffIdentifier.IsValidName(entryId))
                {
                    throw Error(
                        $"Invalid entry id '{entryId}'; a name is one or more of A-Z a-z 0-9 _ -.",
                        lineNumber,
                        raw,
                        CliffDiagnosticCodes.InvalidName);
                }

                entryCount++;
                if (options.MaxEntries > 0 && entryCount > options.MaxEntries)
                {
                    throw Error(
                        $"The document contains {entryCount} entries, exceeding the {options.MaxEntries} entry limit.",
                        lineNumber,
                        raw,
                        CliffDiagnosticCodes.LimitExceeded);
                }

                currentEntry = new CliffEntry { Id = entryId, Line = lineNumber };
                currentGroup.Entries.Add(currentEntry);
                seenEntry = new HashSet<string>(StringComparer.Ordinal);
                lastContainer = null;
                lastKey = null;
                continue;
            }

            if (lastContainer is not null && lastKey is not null)
            {
                string stripped = line.Trim(' ', '\t');
                if (modern && lastKey.StartsWith("x-", StringComparison.Ordinal) &&
                    (StartsQuote(stripped) || stripped.StartsWith('[')))
                {
                    string previous = lastContainer switch
                    {
                        CliffHeader h => h.Extensions[lastKey],
                        CliffGroup g => g.Extensions[lastKey],
                        _ => ((CliffEntry)lastContainer).Extensions[lastKey]
                    };
                    string next = CanonicalExtension(stripped, lineNumber, options);
                    string merged;
                    if (previous.StartsWith('"') && next.StartsWith('"'))
                    {
                        merged = previous[..^1] + next[1..];
                    }
                    else if (previous.StartsWith('[') && next.StartsWith('['))
                    {
                        merged = previous == "[]" ? next : next == "[]" ? previous : previous[..^1] + ", " + next[1..];
                    }
                    else
                    {
                        throw Error("Incompatible extension continuation.", lineNumber, raw);
                    }

                    CheckStringLength(merged, lineNumber, options);
                    AssignExtension(lastContainer, lastKey, CanonicalExtension(merged, lineNumber, options));
                    continue;
                }
                if (StringKeys.Contains(lastKey) && StartsQuote(stripped))
                {
                    string fragment = ParseAdjacentStrings(stripped, lineNumber, raw);
                    string? existing = GetString(lastContainer, lastKey);
                    CheckStringLength((existing ?? string.Empty) + fragment, lineNumber, options);
                    AppendString(lastContainer, lastKey, fragment);

                    continue;
                }

                if (ListKeys.Contains(lastKey) && stripped.StartsWith('['))
                {
                    List<string> items = modern && IsEmptyList(stripped) ? [] : ParseList(stripped, lastKey, lineNumber, raw, options);
                    CheckListCount(lastContainer, lastKey, items.Count, lineNumber, options);
                    AppendList(lastContainer, lastKey, items);
                    continue;
                }

                if (StartsQuote(stripped) || stripped.StartsWith('['))
                {
                    throw Error(
                        $"A continuation line does not match the preceding '{lastKey}' field.",
                        lineNumber,
                        raw);
                }
            }

            (string key, string valueText) = ParseFieldLine(line, lineNumber, raw);
            object container = currentGroup is null
                ? header
                : currentEntry is not null
                    ? currentEntry
                    : currentGroup;
            string scope = ReferenceEquals(container, header) ? "header" :
                ReferenceEquals(container, currentEntry) ? "entry" : "group";
            HashSet<string> seen = scope switch
            {
                "header" => seenHeader,
                "entry" => seenEntry,
                _ => seenGroup
            };
            HashSet<string> allowed = scope switch
            {
                "header" => HeaderKeys,
                "entry" => EntryKeys,
                _ => GroupKeys
            };

            if (!seen.Add(key))
            {
                throw Error(
                    $"{scope} field '{key}' may appear at most once; CLIFF has no repeatable fields.",
                    lineNumber,
                    raw,
                    CliffDiagnosticCodes.DuplicateField);
            }

            if (modern)
            {
                int separator = FindSeparator(line);
                bool replace = line[separator] == ':' && separator + 1 < line.Length && line[separator + 1] == ':';
                if (replace)
                {
                    if (key != "format" && (container == header || !GroupKeys.Contains(key)))
                    {
                        throw Error($"Invalid replacement for {key}.", lineNumber, raw);
                    }
                    valueText = line[(separator + 2)..].Trim(' ', '\t');
                }

                bool clear = replace && valueText.Length == 0;
                IDictionary<string, string> operations = container switch
                {
                    CliffGroup group => group.Operations,
                    CliffEntry entry => entry.Operations,
                    _ => header.Operations
                };
                operations[key] = clear ? "clear" : replace ? "replace" : "assign";
                if (key == "format" && !clear)
                {
                    if (valueText is not ("plain" or "mf1" or "mf2"))
                    {
                        throw Error("Invalid message format.", lineNumber, raw);
                    }
                    if (container is CliffGroup group)
                    {
                        group.Format = valueText;
                    }
                    else if (container is CliffEntry entry)
                    {
                        entry.Format = valueText;
                    }
                    else
                    {
                        header.Format = valueText;
                    }
                }
                if (clear || key == "format")
                {
                    lastContainer = null;
                    lastKey = null;
                    continue;
                }
            }

            if (!allowed.Contains(key) && !key.StartsWith("x-", StringComparison.Ordinal))
            {
                throw Error(
                    $"Unknown {scope} key '{key}'.",
                    lineNumber,
                    raw,
                    CliffDiagnosticCodes.UnknownField);
            }

            if (key.StartsWith("x-", StringComparison.Ordinal))
            {
                string rawValue = modern ? CanonicalExtension(valueText, lineNumber, options) : CheckExtensionValue(valueText, lineNumber, raw, options);
                CheckStringLength(rawValue, lineNumber, options);
                AssignExtension(container, key, rawValue);
            }
            else
            {
                object parsed = modern && key == "emotion" && IsEmptyList(valueText)
                    ? new List<string>() : ParseValue(valueText, key, lineNumber, raw, options);
                if (parsed is string parsedString)
                {
                    CheckStringLength(parsedString, lineNumber, options);
                }

                Assign(container, key, parsed);
            }

            RecordHeaderLine(header, container, key, lineNumber);
            lastContainer = container;
            lastKey = key;
        }

        if (!seenVersion)
        {
            throw new CliffFormatException("The document is empty.");
        }

        if (document.SpecVersion == CliffVersion.V1_2 && options.MaxStringLength > 0)
        {
            var index = document.GroupIndex();
            foreach (var group in document.Groups)
            {
                foreach (var entry in group.Entries)
                {
                    if (document.Resolve(group, entry, index).Context is { } context)
                    {
                        CheckStringLength(context, entry.Line, options);
                    }
                }
            }
        }
        CheckLegacyNames(document);
        return document;
    }

    private static bool IsEmptyList(string text) =>
        text.StartsWith('[') && text.EndsWith(']') && text[1..^1].Trim(' ', '\t').Length == 0;

    internal static void CheckLegacyNames(CliffDocument document)
    {
        if (document.SpecVersion != CliffVersion.V1_0)
        {
            return;
        }

        var names = new List<string> { document.Header.Namespace, document.Header.Clan };
        foreach (CliffGroup group in document.Groups)
        {
            names.AddRange(group.Path.Split('.'));
            names.AddRange(group.Entries.Select(e => e.Id));
        }
        if (names.Any(name => name.Length > 0 && !Regex.IsMatch(name, "^[a-z][a-z0-9-]*$")))
        {
            throw new CliffFormatException("Invalid CLIFF 1.0 name.");
        }
    }

    private static List<string> NormalizeLines(string text, CliffParseOptions options)
    {
        CheckSurrogates(text);

        if (text.StartsWith('\uFEFF'))
        {
            text = text[1..];
        }

        if (text.Contains('\r'))
        {
            text = text.Replace("\r\n", "\n");
            if (text.Contains('\r'))
            {
                int line = text[..text.IndexOf('\r')].Count(c => c == '\n') + 1;
                throw new CliffFormatException("A bare CR is not a valid line ending.", line);
            }
        }

        var lines = text.Split('\n').ToList();
        if (options.MaxLines > 0 && lines.Count > options.MaxLines)
        {
            throw new CliffFormatException(
                $"The document has {lines.Count} lines, which exceeds the limit of {options.MaxLines}.",
                1,
                code: CliffDiagnosticCodes.LimitExceeded);
        }

        for (int index = 0; index < lines.Count; index++)
        {
            if (options.MaxLineLength > 0 && lines[index].Length > options.MaxLineLength)
            {
                throw new CliffFormatException(
                    $"Line {index + 1} is {lines[index].Length} characters long, which exceeds the limit of {options.MaxLineLength}.",
                    index + 1,
                    lines[index][..Math.Min(lines[index].Length, 120)],
                    code: CliffDiagnosticCodes.LimitExceeded);
            }
        }

        return lines;
    }

    private static void CheckSurrogates(string text)
    {
        int line = 1;
        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (char.IsHighSurrogate(character))
            {
                if (index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
                {
                    index++;
                    continue;
                }

                throw new CliffFormatException(
                    "The document contains an unpaired high surrogate.",
                    line,
                    code: CliffDiagnosticCodes.InvalidString);
            }

            if (char.IsLowSurrogate(character))
            {
                throw new CliffFormatException(
                    "The document contains an unpaired low surrogate.",
                    line,
                    code: CliffDiagnosticCodes.InvalidString);
            }

            if (character == '\n')
            {
                line++;
            }
        }
    }

    private static string StripTerminator(string line, int lineNumber)
    {
        int end = line.Length;
        while (end > 0 && (line[end - 1] == ' ' || line[end - 1] == '\t'))
        {
            end--;
        }

        if (end == 0 || (line[end - 1] != ',' && line[end - 1] != ';'))
        {
            return line[..end];
        }

        int index = end - 1;
        int probe = index;
        while (probe > 0 && (line[probe - 1] == ' ' || line[probe - 1] == '\t'))
        {
            probe--;
        }

        if (probe > 0 && (line[probe - 1] == ',' || line[probe - 1] == ';'))
        {
            throw Error(
                "At most one trailing ',' or ';' is allowed on a line.",
                lineNumber,
                line);
        }

        return line[..index];
    }

    private static bool IsIgnorable(string line)
    {
        string trimmed = line.Trim(' ', '\t');
        return trimmed.Length == 0 || trimmed.StartsWith('#');
    }

    private static bool IsValidGroupPath(string path, CliffParseOptions options)
    {
        if (path.Length == 0)
        {
            return false;
        }

        string[] segments = path.Split('.');
        if (options.MaxGroupPathSegments > 0 && segments.Length > options.MaxGroupPathSegments)
        {
            return false;
        }

        foreach (string segment in segments)
        {
            if (!CliffIdentifier.IsValidName(segment))
            {
                return false;
            }
        }

        return true;
    }

    private static (string Key, string Value) ParseFieldLine(string line, int lineNumber, string raw)
    {
        int index = FindSeparator(line);
        if (index < 0)
        {
            throw Error("Expected a 'key: value' or 'key = value' field.", lineNumber, raw);
        }

        string key = line[..index].Trim(' ', '\t');
        string value = line[(index + 1)..].Trim(' ', '\t');
        if (!CliffIdentifier.IsValidName(key))
        {
            throw Error(
                $"Invalid field name '{key}'; a name is one or more of A-Z a-z 0-9 _ -.",
                lineNumber,
                raw,
                CliffDiagnosticCodes.InvalidName);
        }

        return (key, value);
    }

    private static int FindSeparator(string text)
    {
        char? quote = null;
        bool escaped = false;
        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (quote is not null)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (character == '\\')
                {
                    escaped = true;
                }
                else if (character == quote)
                {
                    quote = null;
                }

                continue;
            }

            if (character is '"' or '\'')
            {
                quote = character;
            }
            else if (character is '=' or ':')
            {
                return index;
            }
        }

        return -1;
    }

    private static object ParseValue(
        string text,
        string key,
        int lineNumber,
        string raw,
        CliffParseOptions options)
    {
        if (StringKeys.Contains(key))
        {
            return ParseAdjacentStrings(text, lineNumber, raw);
        }

        if (ListKeys.Contains(key))
        {
            if (!text.StartsWith('['))
            {
                throw Error(
                    $"{key} is list-typed and must be written as a list, even for one item.",
                    lineNumber,
                    raw);
            }

            return ParseList(text, key, lineNumber, raw, options);
        }

        if (TagKeys.Contains(key))
        {
            return ParseTag(text, lineNumber, raw);
        }

        return ParseScalar(text, key, lineNumber, raw);
    }

    private static object ParseScalar(string text, string key, int lineNumber, string raw)
    {
        text = text.Trim(' ', '\t');
        if (text.Length == 0)
        {
            throw Error("An empty value is not allowed.", lineNumber, raw);
        }

        if (StartsQuote(text))
        {
            if (LanguageKeys.Contains(key) || NameKeys.Contains(key) || IntegerKeys.Contains(key))
            {
                throw Error(
                    $"{key} is not a string field; remove the quotes.",
                    lineNumber,
                    raw,
                    CliffDiagnosticCodes.InvalidName);
            }

            return ParseUnquoteExactly(text, lineNumber, raw);
        }

        if (LanguageKeys.Contains(key))
        {
            if (!CliffLanguageTag.IsValid(text))
            {
                throw Error($"'{text}' is not a plausible BCP 47 language tag.", lineNumber, raw);
            }

            return text;
        }

        if (NameKeys.Contains(key))
        {
            if (!CliffIdentifier.IsValidName(text))
            {
                throw Error(
                    $"'{text}' is not a valid name (one or more of A-Z a-z 0-9 _ -).",
                    lineNumber,
                    raw,
                    CliffDiagnosticCodes.InvalidName);
            }

            return text;
        }

        if (IntegerKeys.Contains(key))
        {
            if (!text.All(IsAsciiDigit) ||
                !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ||
                value <= 0)
            {
                throw Error($"'{text}' is not a positive integer.", lineNumber, raw);
            }

            return value;
        }

        if (CliffIdentifier.IsValidName(text))
        {
            return text;
        }

        throw Error($"'{text}' is not a valid name, string, or integer.", lineNumber, raw);
    }

    private static string ParseTag(string text, int lineNumber, string raw)
    {
        text = text.Trim(' ', '\t');
        if (text.Length == 0)
        {
            throw Error("An empty tag is not allowed.", lineNumber, raw);
        }

        if (StartsQuote(text))
        {
            throw Error("Tag values are unquoted lowercase words; remove the quotes.", lineNumber, raw);
        }

        if (CliffIdentifier.IsValidTag(text) || CliffLanguageTag.IsValid(text))
        {
            return text;
        }

        throw Error($"'{text}' is not a valid tag (lowercase kebab-case required).", lineNumber, raw,
            CliffDiagnosticCodes.InvalidTag);
    }

    private static List<string> ParseList(
        string text,
        string key,
        int lineNumber,
        string raw,
        CliffParseOptions options)
    {
        text = text.Trim(' ', '\t');
        if (!text.StartsWith('['))
        {
            throw Error($"{key} must be a single-line list.", lineNumber, raw);
        }

        if (!text.EndsWith(']'))
        {
            throw Error("Unclosed list; the closing bracket must be on the same line.", lineNumber, raw);
        }

        string body = text[1..^1].Trim(' ', '\t');
        if (body.Length == 0)
        {
            if (key == "emotion")
            {
                throw Error("emotion must contain at least one tag.", lineNumber, raw);
            }

            return [];
        }

        List<string> parts = SplitListItems(body, lineNumber, raw);
        if (options.MaxListItems > 0 && parts.Count > options.MaxListItems)
        {
            throw Error(
                $"{key} contains {parts.Count} items, which exceeds the limit of {options.MaxListItems}.",
                lineNumber,
                raw,
                CliffDiagnosticCodes.LimitExceeded);
        }

        var items = new List<string>(parts.Count);
        foreach (string part in parts)
        {
            string item = part.Trim(' ', '\t');
            if (item.Length == 0)
            {
                throw Error("Empty list item.", lineNumber, raw);
            }

            if (item.StartsWith('['))
            {
                throw Error("Nested lists are not allowed.", lineNumber, raw);
            }

            if (key is "dependency" or "reference")
            {
                if (!StartsQuote(item))
                {
                    throw Error($"{key} list items must be quoted strings.", lineNumber, raw);
                }

                string value = ParseUnquoteExactly(item, lineNumber, raw);
                CheckStringLength(value, lineNumber, options);
                items.Add(value);
                continue;
            }

            if (key == "emotion")
            {
                string value = ParseTag(item, lineNumber, raw);
                CheckStringLength(value, lineNumber, options);
                items.Add(value);
                continue;
            }

            if (key == "extension")
            {
                string value;
                if (StartsQuote(item))
                {
                    value = ParseUnquoteExactly(item, lineNumber, raw);
                }
                else if (item.All(IsAsciiDigit) ||
                         CliffIdentifier.IsValidName(item) ||
                         CliffLanguageTag.IsValid(item))
                {
                    value = item;
                }
                else
                {
                    throw Error(
                        $"'{item}' is not a valid string, integer, name, or language tag.",
                        lineNumber,
                        raw);
                }

                CheckStringLength(value, lineNumber, options);
                items.Add(value);
                continue;
            }

            if (StartsQuote(item))
            {
                string value = ParseUnquoteExactly(item, lineNumber, raw);
                CheckStringLength(value, lineNumber, options);
                items.Add(value);
            }
            else
            {
                string value = ParseTag(item, lineNumber, raw);
                CheckStringLength(value, lineNumber, options);
                items.Add(value);
            }
        }

        return items;
    }

    private static List<string> SplitListItems(string body, int lineNumber, string raw)
    {
        var parts = new List<string>();
        var buffer = new StringBuilder();
        char? quote = null;
        bool escaped = false;

        foreach (char character in body)
        {
            if (quote is not null)
            {
                buffer.Append(character);
                if (escaped)
                {
                    escaped = false;
                }
                else if (character == '\\')
                {
                    escaped = true;
                }
                else if (character == quote)
                {
                    quote = null;
                }

                continue;
            }

            if (character is '"' or '\'')
            {
                quote = character;
                buffer.Append(character);
            }
            else if (character == ',')
            {
                parts.Add(buffer.ToString().Trim(' ', '\t'));
                buffer.Clear();
            }
            else
            {
                buffer.Append(character);
            }
        }

        if (quote is not null)
        {
            throw Error("Unterminated string inside a list.", lineNumber, raw);
        }

        string tail = buffer.ToString().Trim(' ', '\t');
        if (tail.Length > 0)
        {
            parts.Add(tail);
        }

        return parts;
    }

    private static string ParseAdjacentStrings(string text, int lineNumber, string raw)
    {
        text = text.Trim(' ', '\t');
        if (text.Length == 0)
        {
            throw Error("An empty value is not allowed.", lineNumber, raw);
        }

        var builder = new StringBuilder();
        string rest = text;
        while (rest.Length > 0)
        {
            if (!StartsQuote(rest))
            {
                throw Error("Expected a quoted string.", lineNumber, raw);
            }

            (string value, string after) = ParseStringAt(rest, lineNumber, raw);
            builder.Append(value);
            rest = after.TrimStart(' ', '\t');
        }

        return builder.ToString();
    }

    private static string ParseUnquoteExactly(string text, int lineNumber, string raw)
    {
        text = text.Trim(' ', '\t');
        if (!StartsQuote(text))
        {
            throw Error("Expected a quoted string.", lineNumber, raw);
        }

        (string value, string rest) = ParseStringAt(text, lineNumber, raw);
        if (rest.Trim(' ', '\t').Length > 0)
        {
            throw Error("Unexpected content after the closing quote.", lineNumber, raw);
        }

        return value;
    }

    private static (string Value, string Remainder) ParseStringAt(string text, int lineNumber, string raw)
    {
        char quote = text[0];
        var buffer = new StringBuilder();
        for (int index = 1; index < text.Length; index++)
        {
            char character = text[index];
            if (character == quote)
            {
                try
                {
                    string value = CliffString.Unescape(buffer.ToString(), quote);
                    return (value, text[(index + 1)..]);
                }
                catch (FormatException exception)
                {
                    throw Error(exception.Message, lineNumber, raw, CliffDiagnosticCodes.InvalidString);
                }
            }

            if (character == '\\')
            {
                if (index + 1 >= text.Length)
                {
                    throw Error("A string ends with a trailing backslash.", lineNumber, raw);
                }

                buffer.Append(character);
                buffer.Append(text[++index]);
                continue;
            }

            if (character is '\n' or '\r' or '\t' || char.IsControl(character))
            {
                throw Error("A raw control character is not allowed inside a string.", lineNumber, raw);
            }

            buffer.Append(character);
        }

        throw Error("Unterminated string.", lineNumber, raw);
    }

    internal static string CanonicalExtension(string text, int line, CliffParseOptions options)
    {
        string value = CheckExtensionValue(text, line, text, options);
        if (StartsQuote(value))
        {
            return CliffString.QuoteExact(ParseAdjacentStrings(value, line, text));
        }

        if (!value.StartsWith('['))
        {
            return value;
        }

        if (IsEmptyList(value))
        {
            return "[]";
        }

        var items = SplitListItems(value[1..^1], line, text);
        return "[" + string.Join(", ", items.Select(item => StartsQuote(item)
            ? CliffString.QuoteExact(ParseUnquoteExactly(item, line, text)) : item)) + "]";
    }

    private static string CheckExtensionValue(
        string text,
        int lineNumber,
        string raw,
        CliffParseOptions options)
    {
        string value = text.Trim(' ', '\t');
        if (value.Length == 0)
        {
            throw Error("An empty extension value is not allowed.", lineNumber, raw);
        }

        if (value.StartsWith('['))
        {
            _ = ParseList(value, "extension", lineNumber, raw, options);
        }
        else if (StartsQuote(value))
        {
            _ = ParseAdjacentStrings(value, lineNumber, raw);
        }
        else if (!value.All(IsAsciiDigit) &&
                 !CliffIdentifier.IsValidName(value) &&
                 !CliffLanguageTag.IsValid(value))
        {
            throw Error($"'{value}' is not a valid string, list, integer, or name.", lineNumber, raw);
        }

        return value;
    }

    /// <summary>
    ///     Returns whether the text is a valid raw value for an extension field.
    /// </summary>
    internal static bool IsValidExtensionValue(string text, CliffParseOptions options)
    {
        try
        {
            _ = CheckExtensionValue(text, 1, text, options);
            return true;
        }
        catch (CliffFormatException)
        {
            return false;
        }
    }

    private static string? GetString(object container, string key)
    {
        return container switch
        {
            CliffHeader header => key switch
            {
                "version" => header.Version,
                "title" => header.Title,
                "info" => header.Info,
                "standard" => header.Standard,
                _ => null
            },
            CliffGroup group when key == "context" => group.Context,
            CliffEntry entry => key switch
            {
                "source" => entry.Source,
                "target" => entry.Target,
                "context" => entry.Context,
                "reviewer" => entry.Reviewer,
                _ => null
            },
            _ => null
        };
    }

    private static int CurrentListCount(object container, string key)
    {
        return container switch
        {
            CliffHeader header when key == "dependency" => header.Dependencies.Count,
            CliffGroup group when key == "emotion" => group.Emotions.Count,
            CliffEntry entry when key == "emotion" => entry.Emotions.Count,
            CliffEntry entry when key == "reference" => entry.References.Count,
            _ => 0
        };
    }

    private static void CheckListCount(
        object container,
        string key,
        int additional,
        int lineNumber,
        CliffParseOptions options)
    {
        if (options.MaxListItems <= 0)
        {
            return;
        }

        int total = CurrentListCount(container, key) + additional;
        if (total > options.MaxListItems)
        {
            throw new CliffFormatException(
                $"{key} contains {total} items in total, which exceeds the limit of {options.MaxListItems}.",
                lineNumber,
                code: CliffDiagnosticCodes.LimitExceeded);
        }
    }

    private static void AppendString(object container, string key, string fragment)
    {
        switch (container)
        {
            case CliffHeader header:
                switch (key)
                {
                    case "version":
                        header.Version = (header.Version ?? string.Empty) + fragment;
                        break;
                    case "title":
                        header.Title = (header.Title ?? string.Empty) + fragment;
                        break;
                    case "info":
                        header.Info = (header.Info ?? string.Empty) + fragment;
                        break;
                    case "standard":
                        header.Standard = (header.Standard ?? string.Empty) + fragment;
                        break;
                }

                break;
            case CliffGroup group when key == "context":
                group.Context = (group.Context ?? string.Empty) + fragment;
                break;
            case CliffEntry entry:
                switch (key)
                {
                    case "source":
                        entry.Source += fragment;
                        break;
                    case "target":
                        entry.Target = (entry.Target ?? string.Empty) + fragment;
                        break;
                    case "context":
                        entry.Context = (entry.Context ?? string.Empty) + fragment;
                        break;
                    case "reviewer":
                        entry.Reviewer = (entry.Reviewer ?? string.Empty) + fragment;
                        break;
                }

                break;
        }
    }

    private static void AppendList(object container, string key, List<string> items)
    {
        switch (container)
        {
            case CliffHeader header when key == "dependency":
                header.Dependencies.AddRange(items);
                break;
            case CliffGroup group when key == "emotion":
                group.Emotions.AddRange(items);
                break;
            case CliffEntry entry:
                if (key == "emotion")
                {
                    entry.Emotions.AddRange(items);
                }
                else if (key == "reference")
                {
                    entry.References.AddRange(items);
                }

                break;
        }
    }

    private static void AssignExtension(object container, string key, string rawValue)
    {
        switch (container)
        {
            case CliffHeader header:
                header.Extensions[key] = rawValue;
                break;
            case CliffGroup group:
                group.Extensions[key] = rawValue;
                break;
            case CliffEntry entry:
                entry.Extensions[key] = rawValue;
                break;
        }
    }

    private static void Assign(object container, string key, object parsed)
    {
        switch (container)
        {
            case CliffHeader header:
                switch (key)
                {
                    case "namespace":
                        header.Namespace = (string)parsed;
                        break;
                    case "clan":
                        header.Clan = (string)parsed;
                        break;
                    case "source-language":
                        header.SourceLanguage = (string)parsed;
                        break;
                    case "target-language":
                        header.TargetLanguage = (string)parsed;
                        break;
                    case "version":
                        header.Version = (string)parsed;
                        break;
                    case "variant":
                        header.VariantTag = (string)parsed;
                        break;
                    case "title":
                        header.Title = (string)parsed;
                        break;
                    case "info":
                        header.Info = (string)parsed;
                        break;
                    case "standard":
                        header.Standard = (string)parsed;
                        break;
                    case "dependency":
                        header.Dependencies.AddRange((List<string>)parsed);
                        break;
                }

                break;
            case CliffGroup group:
                switch (key)
                {
                    case "context":
                        group.Context = (string)parsed;
                        break;
                    case "type":
                        group.Type = (string)parsed;
                        break;
                    case "emotion":
                        group.Emotions.AddRange((List<string>)parsed);
                        break;
                    case "max-width":
                        group.MaxWidth = (int)parsed;
                        break;
                }

                break;
            case CliffEntry entry:
                switch (key)
                {
                    case "source":
                        entry.Source = (string)parsed;
                        break;
                    case "target":
                        entry.Target = (string)parsed;
                        break;
                    case "type":
                        entry.Type = (string)parsed;
                        break;
                    case "emotion":
                        entry.Emotions.AddRange((List<string>)parsed);
                        break;
                    case "status":
                        entry.Status = (string)parsed;
                        break;
                    case "context":
                        entry.Context = (string)parsed;
                        break;
                    case "max-width":
                        entry.MaxWidth = (int)parsed;
                        break;
                    case "reference":
                        entry.References.AddRange((List<string>)parsed);
                        break;
                    case "reviewer":
                        entry.Reviewer = (string)parsed;
                        break;
                }

                break;
        }
    }

    private static void CheckStringLength(string value, int lineNumber, CliffParseOptions options)
    {
        if (options.MaxStringLength > 0 && value.Length > options.MaxStringLength)
        {
            throw new CliffFormatException(
                $"A string is {value.Length} characters long, which exceeds the limit of {options.MaxStringLength}.",
                lineNumber,
                code: CliffDiagnosticCodes.LimitExceeded);
        }
    }

    private static void RecordHeaderLine(
        CliffHeader header,
        object container,
        string key,
        int lineNumber)
    {
        if (ReferenceEquals(container, header))
        {
            header.Lines[key] = lineNumber;
        }
    }

    private static bool IsAsciiDigit(char character)
    {
        return character is >= '0' and <= '9';
    }

    private static bool StartsQuote(string text)
    {
        return text.Length > 0 && text[0] is '"' or '\'';
    }

    private static CliffFormatException Error(
        string message,
        int line,
        string? text = null,
        string code = CliffDiagnosticCodes.Syntax)
    {
        return new CliffFormatException(message, line, text, code: code);
    }
}
