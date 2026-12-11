using System.Collections.ObjectModel;
using System.Text;
using System.Text.RegularExpressions;

namespace CliffFormat;

internal static partial class CliffParser
{
    private static readonly Regex TolerantVersionPattern = new(
        "^\\s*cliff\\s+(1\\.(?:0|1)(?:\\.\\d+)*)\\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex WhitespacePattern = new(
        "\\s+",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex IllegalNamePattern = new(
        "[^A-Za-z0-9_-]",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex HyphenRunPattern = new(
        "-{2,}",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static CliffDocument ParseTolerantCore(string text, CliffParseOptions options)
    {
        var document = new CliffDocument { SourceText = text };
        try
        {
            return ParseTolerantDocument(text, options, document);
        }
        catch (CliffFormatException exception)
        {
            if (exception.Repairs.Count == 0)
            {
                exception.Repairs = document.Repairs;
            }

            throw;
        }
    }

    private static CliffDocument ParseTolerantDocument(
        string text,
        CliffParseOptions options,
        CliffDocument document)
    {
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
        Collection<CliffRepair> repairs = document.Repairs;
        CliffHeader header = document.Header;
        var seenHeader = new HashSet<string>(StringComparer.Ordinal);
        var seenGroup = new HashSet<string>(StringComparer.Ordinal);
        var seenEntry = new HashSet<string>(StringComparer.Ordinal);
        var seenPaths = new HashSet<string>(StringComparer.Ordinal);
        var seenEntryIds = new HashSet<string>(StringComparer.Ordinal);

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
            string line = StripTerminator(raw, lineNumber);

            if (IsIgnorable(line))
            {
                lastContainer = null;
                lastKey = null;
                continue;
            }

            if (!seenVersion)
            {
                Match strictVersion = VersionPattern.Match(line);
                if (strictVersion.Success)
                {
                    document.SpecVersion = CliffVersion.Parse(strictVersion.Groups[1].Value);
                    seenVersion = true;
                    continue;
                }

                Match tolerantVersion = TolerantVersionPattern.Match(line);
                if (tolerantVersion.Success)
                {
                    string declared = tolerantVersion.Groups[1].Value;
                    string[] parts = declared.Split('.');
                    string minor = $"{parts[0]}.{parts[1]}";
                    document.SpecVersion = CliffVersion.Parse(minor);
                    seenVersion = true;
                    RecordRepair(
                        repairs,
                        lineNumber,
                        "version",
                        "accepted a differently-spelled version line",
                        raw.Trim(),
                        $"CLIFF {minor}");
                    continue;
                }

                Match unsupported = UnsupportedVersionPattern.Match(line);
                if (unsupported.Success)
                {
                    throw Error(
                        $"Unsupported CLIFF version '{unsupported.Groups[1].Value}'; this implementation supports 1.0 and 1.1.",
                        lineNumber,
                        raw,
                        CliffDiagnosticCodes.UnsupportedVersion);
                }

                // No version line: leave the line for normal field handling.
            }

            Match sectionMatch = SectionPattern.Match(line);
            bool sectionIsMarker = sectionMatch.Success &&
                                   MarkerBeginsWithIdentifier(sectionMatch.Groups[1].Value, false);
            bool sectionIsListContinuation = sectionMatch.Success &&
                                             !sectionIsMarker &&
                                             lastContainer is not null &&
                                             lastKey is not null &&
                                             ListKeys.Contains(lastKey) &&
                                             line.TrimStart().StartsWith('[');
            if (sectionMatch.Success && !sectionIsMarker && !sectionIsListContinuation)
            {
                throw Error(
                    "Expected a 'key: value' or 'key = value' field.",
                    lineNumber,
                    raw);
            }

            if (sectionIsMarker)
            {
                string originalPath = sectionMatch.Groups[1].Value;
                string groupPath = NormalizeTolerantPath(
                    originalPath,
                    seenPaths,
                    lineNumber,
                    repairs,
                    options.CollisionBehavior);

                int groupPathSegments = groupPath.Split('.').Length;
                if (options.MaxGroupPathSegments > 0 &&
                    groupPathSegments > options.MaxGroupPathSegments)
                {
                    throw Error(
                        $"The group path has {groupPathSegments} segments, exceeding the {options.MaxGroupPathSegments} segment limit.",
                        lineNumber,
                        raw,
                        CliffDiagnosticCodes.LimitExceeded);
                }

                currentGroup = new CliffGroup { Path = groupPath, Line = lineNumber };
                document.Groups.Add(currentGroup);
                currentEntry = null;
                seenGroup = new HashSet<string>(StringComparer.Ordinal);
                seenEntry = new HashSet<string>(StringComparer.Ordinal);
                lastContainer = null;
                lastKey = null;
                continue;
            }

            Match entryMatch = EntryPattern.Match(line);
            if (entryMatch.Success && MarkerBeginsWithIdentifier(entryMatch.Groups[1].Value, true))
            {
                if (currentGroup is null)
                {
                    throw Error("An entry is declared before any [group] section.", lineNumber, raw);
                }

                string originalId = entryMatch.Groups[1].Value;
                string trimmedId = originalId.Trim();
                string idText = originalId;
                if (StartsQuote(trimmedId))
                {
                    idText = ParseUnquoteExactly(trimmedId, lineNumber, raw);
                    if (idText.Trim().Length == 0)
                    {
                        throw Error(
                            "An entry id must contain at least one name character.",
                            lineNumber,
                            raw,
                            CliffDiagnosticCodes.InvalidName);
                    }

                    RecordRepair(
                        repairs,
                        lineNumber,
                        "name-quote",
                        "removed the quotes around an entry id",
                        trimmedId,
                        idText);
                }

                string normalized = NormalizeTolerantName(
                    idText,
                    "entry",
                    lineNumber,
                    repairs);

                string uniqueId = UniqueTolerantIdentifier(
                    normalized,
                    seenEntryIds,
                    lineNumber,
                    repairs,
                    "disambiguated a duplicate entry id",
                    options.CollisionBehavior);
                entryCount++;
                if (options.MaxEntries > 0 && entryCount > options.MaxEntries)
                {
                    throw Error(
                        $"The document contains {entryCount} entries, exceeding the {options.MaxEntries} entry limit.",
                        lineNumber,
                        raw,
                        CliffDiagnosticCodes.LimitExceeded);
                }

                currentEntry = new CliffEntry { Id = uniqueId, Line = lineNumber };
                currentGroup.Entries.Add(currentEntry);
                seenEntry = new HashSet<string>(StringComparer.Ordinal);
                lastContainer = null;
                lastKey = null;
                continue;
            }

            (int Start, int End)? quotedKey = QuotedKeySpan(line);
            if (quotedKey is null && lastContainer is not null && lastKey is not null)
            {
                string stripped = line.Trim();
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
                    List<string> items = TolerantList(stripped, lastKey, lineNumber, raw, options, repairs);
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

            if (quotedKey is not null)
            {
                int start = quotedKey.Value.Start;
                int end = quotedKey.Value.End;
                string before = line[start..end];
                string bare = line[(start + 1)..(end - 1)];
                RecordRepair(
                    repairs,
                    lineNumber,
                    "name-quote",
                    "removed the quotes around a key",
                    before,
                    bare);
                line = line[..start] + bare + line[end..];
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
                string rawValue = CheckExtensionValue(valueText, lineNumber, raw, options);
                CheckStringLength(rawValue, lineNumber, options);
                if (seen.Contains(key))
                {
                    throw Error(
                        $"{key}: a repeated extension field is not a tolerant relaxation.",
                        lineNumber,
                        raw,
                        CliffDiagnosticCodes.DuplicateField);
                }
                else
                {
                    seen.Add(key);
                    AssignExtension(container, key, rawValue);
                }

                RecordHeaderLine(header, container, key, lineNumber);
                lastContainer = container;
                lastKey = key;
                continue;
            }

            object parsed = TolerantValue(valueText, key, lineNumber, raw, options, repairs);
            if (parsed is string parsedString)
            {
                CheckStringLength(parsedString, lineNumber, options);

                if (key is "namespace" or "clan")
                {
                    string normalized = NormalizeTolerantName(
                        parsedString,
                        key == "namespace" ? "ns" : "clan",
                        lineNumber,
                        repairs);
                    if (normalized != parsedString)
                    {
                        parsed = normalized;
                    }
                }
            }

            if (seen.Contains(key))
            {
                if (parsed is List<string> parsedList)
                {
                    CheckListCount(container, key, parsedList.Count, lineNumber, options);
                }

                if (parsed is string parsedText && !key.StartsWith("x-", StringComparison.Ordinal))
                {
                    CheckStringLength(
                        (GetString(container, key) ?? string.Empty) + parsedText,
                        lineNumber,
                        options);
                }

                MergeTolerant(container, key, parsed, lineNumber, repairs);
            }
            else
            {
                seen.Add(key);
                Assign(container, key, parsed);
            }

            RecordHeaderLine(header, container, key, lineNumber);
            lastContainer = container;
            lastKey = key;
        }

        if (!seenVersion)
        {
            throw Error(
                "The CLIFF version line is required; a missing version line is not a tolerant relaxation.",
                1,
                null);
        }

        return document;
    }

    private static void RecordRepair(
        ICollection<CliffRepair> repairs,
        int line,
        string category,
        string message,
        string? before = null,
        string? after = null)
    {
        repairs.Add(new CliffRepair(line, category, message, before, after));
    }

    private static bool MarkerBeginsWithIdentifier(string content, bool allowQuote)
    {
        string text = content.Trim();
        if (text.Length == 0)
        {
            return true;
        }

        if (allowQuote && StartsQuote(text))
        {
            return true;
        }

        return text[0] is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-';
    }

    private static (int Start, int End)? QuotedKeySpan(string line)
    {
        int start = line.Length - line.TrimStart().Length;
        string text = line[start..];
        if (text.Length == 0 || !StartsQuote(text))
        {
            return null;
        }

        char quote = text[0];
        bool escaped = false;
        int index = 1;
        for (; index < text.Length; index++)
        {
            char character = text[index];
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
                break;
            }
        }

        if (index >= text.Length)
        {
            return null;
        }

        string remainder = text[(index + 1)..].TrimStart();
        if (remainder.Length == 0 || (remainder[0] != ':' && remainder[0] != '='))
        {
            return null;
        }

        return (start, start + index + 1);
    }

    private static string NormalizeTolerantName(
        string text,
        string kind,
        int line,
        ICollection<CliffRepair> repairs,
        bool recordRepair = true)
    {
        if (CliffIdentifier.IsValidName(text))
        {
            return text;
        }

        string normalized = text.Normalize(NormalizationForm.FormKC).Trim();
        normalized = WhitespacePattern.Replace(normalized, "-");
        normalized = IllegalNamePattern.Replace(normalized, "-");
        normalized = HyphenRunPattern.Replace(normalized, "-");
        normalized = normalized.Trim('-');
        if (normalized.Length == 0)
        {
            normalized = kind switch
            {
                "entry" => "entry",
                "ns" => "ns",
                "clan" => "clan",
                _ => "group"
            };
        }

        if (recordRepair)
        {
            RecordRepair(
                repairs,
                line,
                "name-normalized",
                $"normalized a {kind}",
                text,
                normalized);
        }

        return normalized;
    }

    private static string NormalizeTolerantPath(
        string path,
        HashSet<string> seenPaths,
        int line,
        ICollection<CliffRepair> repairs,
        CliffCollisionBehavior collisionBehavior)
    {
        var segments = path.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(segment => NormalizeTolerantName(
                segment.Trim(),
                "group segment",
                line,
                repairs,
                false))
            .ToList();
        if (segments.Count == 0)
        {
            segments.Add("group");
        }

        string normalized = string.Join(".", segments);
        if (normalized != path)
        {
            RecordRepair(
                repairs,
                line,
                "name-normalized",
                "normalized a group path",
                path,
                normalized);
        }

        return UniqueTolerantIdentifier(
            normalized,
            seenPaths,
            line,
            repairs,
            "disambiguated a duplicate section path",
            collisionBehavior);
    }

    private static string UniqueTolerantIdentifier(
        string candidate,
        HashSet<string> used,
        int line,
        ICollection<CliffRepair> repairs,
        string message,
        CliffCollisionBehavior collisionBehavior)
    {
        if (used.Add(candidate))
        {
            return candidate;
        }

        if (collisionBehavior == CliffCollisionBehavior.Reject)
        {
            throw Error(
                $"Duplicate identifier '{candidate}'.",
                line,
                null,
                CliffDiagnosticCodes.DuplicateEntryId);
        }

        int suffix = 2;
        string next;
        do
        {
            next = $"{candidate}-{suffix++}";
        } while (!used.Add(next));

        RecordRepair(repairs, line, "id-collision", message, candidate, next);
        return next;
    }

    private static string TolerantTag(
        string text,
        string key,
        int line,
        string raw,
        ICollection<CliffRepair> repairs)
    {
        text = text.Trim();
        if (text.Length == 0)
        {
            throw Error("An empty tag is not allowed.", line, raw);
        }

        if (StartsQuote(text))
        {
            string unquoted = ParseUnquoteExactly(text, line, raw);
            RecordRepair(
                repairs,
                line,
                "tag-quote",
                $"{key}: removed the quotes around a tag value",
                text,
                unquoted);
            text = unquoted;
        }

        IReadOnlyCollection<string>? allowed = key switch
        {
            "variant" => CliffVocabulary.VariantTags,
            "type" => CliffVocabulary.TypeTags,
            "status" => CliffVocabulary.StatusTags,
            "emotion" => CliffVocabulary.EmotionTags,
            _ => null
        };

        if (CliffIdentifier.IsValidTag(text))
        {
            return text;
        }

        if (allowed is not null)
        {
            throw Error(
                $"{key}: invalid tag '{text}'; allowed: {string.Join(", ", allowed.OrderBy(value => value, StringComparer.Ordinal))}.",
                line,
                raw,
                CliffDiagnosticCodes.InvalidTag);
        }

        throw Error($"'{text}' is not a valid tag (lowercase kebab-case required).", line, raw);
    }

    private static List<string> TolerantList(
        string text,
        string key,
        int line,
        string raw,
        CliffParseOptions options,
        ICollection<CliffRepair> repairs)
    {
        text = text.Trim();
        if (!text.StartsWith('['))
        {
            throw Error($"{key} must be a single-line list.", line, raw);
        }

        if (!text.EndsWith(']'))
        {
            throw Error("Unclosed list; the closing bracket must be on the same line.", line, raw);
        }

        string body = text[1..^1].Trim();
        if (body.Length == 0)
        {
            if (key == "emotion")
            {
                throw Error("emotion must contain at least one tag.", line, raw);
            }

            return [];
        }

        List<string> parts = SplitListItems(body, line, raw);
        if (options.MaxListItems > 0 && parts.Count > options.MaxListItems)
        {
            throw Error(
                $"{key} contains {parts.Count} items, which exceeds the limit of {options.MaxListItems}.",
                line,
                raw,
                CliffDiagnosticCodes.LimitExceeded);
        }

        var items = new List<string>();
        foreach (string part in parts)
        {
            string item = part.Trim();
            if (item.Length == 0)
            {
                throw Error("Empty list item.", line, raw);
            }

            if (item.StartsWith('['))
            {
                throw Error(
                    $"{key}: nested lists are not allowed.",
                    line,
                    raw);
            }

            string value = TolerantListItem(item, key, line, raw, repairs);
            CheckStringLength(value, line, options);
            items.Add(value);
        }

        return items;
    }

    private static string TolerantListItem(
        string item,
        string key,
        int line,
        string raw,
        ICollection<CliffRepair> repairs)
    {
        if (key is "dependency" or "reference")
        {
            if (!StartsQuote(item))
            {
                throw Error($"{key} list items must be quoted strings.", line, raw);
            }

            return ParseUnquoteExactly(item, line, raw);
        }

        if (key == "extension")
        {
            if (StartsQuote(item))
            {
                return ParseUnquoteExactly(item, line, raw);
            }

            if (item.All(IsAsciiDigit) ||
                CliffIdentifier.IsValidName(item) ||
                CliffLanguageTag.IsValid(item))
            {
                return item;
            }

            throw Error(
                $"'{item}' is not a valid string, integer, name, or language tag.",
                line,
                raw);
        }

        return TolerantTag(item, key == "emotion" ? "emotion" : key, line, raw, repairs);
    }

    private static object TolerantValue(
        string text,
        string key,
        int line,
        string raw,
        CliffParseOptions options,
        ICollection<CliffRepair> repairs)
    {
        text = text.Trim();
        if (StringKeys.Contains(key))
        {
            return ParseAdjacentStrings(text, line, raw);
        }

        if (ListKeys.Contains(key))
        {
            if (text.StartsWith('['))
            {
                return TolerantList(text, key, line, raw, options, repairs);
            }

            var parts = SplitListItems(text, line, raw)
                .Where(part => part.Trim().Length > 0)
                .Select(part => part.Trim())
                .ToList();
            if (parts.Count == 0)
            {
                throw Error($"{key} list is empty.", line, raw);
            }

            var items = parts.Select(part => TolerantListItem(part, key, line, raw, repairs)).ToList();
            RecordRepair(
                repairs,
                line,
                "list-shape",
                $"{key}: accepted a bare value as a list",
                text,
                $"[{string.Join(", ", items)}]");
            return items;
        }

        if (TagKeys.Contains(key))
        {
            return TolerantTag(text, key, line, raw, repairs);
        }

        if (NameKeys.Contains(key))
        {
            if (StartsQuote(text))
            {
                throw Error(
                    $"{key} is not a string field; remove the quotes.",
                    line,
                    raw,
                    CliffDiagnosticCodes.InvalidName);
            }

            return NormalizeTolerantName(
                text,
                key == "namespace" ? "ns" : "clan",
                line,
                repairs);
        }

        return ParseScalar(text, key, line, raw);
    }

    private static void MergeTolerant(
        object container,
        string key,
        object parsed,
        int line,
        ICollection<CliffRepair> repairs)
    {
        object? current = TolerantCurrent(container, key);
        if (parsed is List<string> parsedList && current is IList<string> currentList)
        {
            RecordRepair(
                repairs,
                line,
                "field-repeat",
                $"{key}: appended a repeated field instead of rejecting it",
                string.Join(", ", currentList),
                string.Join(", ", currentList.Concat(parsedList)));
            currentList.AddRange(parsedList);
            return;
        }

        if (parsed is string parsedString && current is string currentString)
        {
            if (StringKeys.Contains(key))
            {
                RecordRepair(
                    repairs,
                    line,
                    "field-repeat",
                    $"{key}: concatenated a repeated string field",
                    currentString,
                    currentString + parsedString);
                AppendString(container, key, parsedString);
                return;
            }

            throw Error(
                $"{key}: a repeated non-string field is not a tolerant relaxation.",
                line,
                code: CliffDiagnosticCodes.DuplicateField);
        }

        if (current is not null)
        {
            throw Error(
                $"{key}: a repeated non-string, non-list field is not a tolerant relaxation.",
                line,
                code: CliffDiagnosticCodes.DuplicateField);
        }

        Assign(container, key, parsed);
    }

    private static object? TolerantCurrent(object container, string key)
    {
        switch (container)
        {
            case CliffHeader header:
                return key switch
                {
                    "dependency" => header.Dependencies,
                    "version" => header.Version,
                    "variant" => header.VariantTag,
                    "title" => header.Title,
                    "info" => header.Info,
                    "standard" => header.Standard,
                    "namespace" => header.Namespace,
                    "clan" => header.Clan,
                    "source-language" => header.SourceLanguage,
                    "target-language" => header.TargetLanguage,
                    _ => null
                };
            case CliffGroup group:
                return key switch
                {
                    "emotion" => group.Emotions,
                    "context" => group.Context,
                    "type" => group.Type,
                    "max-width" => group.MaxWidth,
                    _ => null
                };
            case CliffEntry entry:
                return key switch
                {
                    "emotion" => entry.Emotions,
                    "reference" => entry.References,
                    "source" => entry.Source,
                    "target" => entry.Target,
                    "type" => entry.Type,
                    "status" => entry.Status,
                    "context" => entry.Context,
                    "max-width" => entry.MaxWidth,
                    "reviewer" => entry.Reviewer,
                    _ => null
                };
            default:
                return null;
        }
    }
}
