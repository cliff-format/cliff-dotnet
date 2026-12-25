using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

namespace CliffFormat;

internal static class CliffValidator
{
    private static readonly Regex LanguageDirectoryPattern = new(
        "^[A-Za-z]{2,3}(?:-[A-Za-z0-9]{1,8})*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex StyleKebabPattern = new(
        "^[a-z0-9]+(?:-[a-z0-9]+)*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex StylePascalPattern = new(
        "^[A-Z][A-Za-z0-9]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex PositionalNamePattern = new(
        "^[0-9]+[^A-Za-z]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static List<CliffDiagnostic> Validate(
        CliffDocument document,
        CliffValidateOptions options)
    {
        Guard.NotNull(document, nameof(document));
        Guard.NotNull(options, nameof(options));

        var diagnostics = new List<CliffDiagnostic>();
        CliffHeader header = document.Header;

        RequireHeaderField(header, "namespace", header.Namespace, diagnostics);
        RequireHeaderField(header, "clan", header.Clan, diagnostics);
        RequireHeaderField(header, "source-language", header.SourceLanguage, diagnostics);
        RequireHeaderField(header, "target-language", header.TargetLanguage, diagnostics);

        ValidateName("namespace", header.Namespace, HeaderLine(header, "namespace"), diagnostics);
        ValidateName("clan", header.Clan, HeaderLine(header, "clan"), diagnostics);
        ValidateLanguageTag(
            "source-language",
            header.SourceLanguage,
            HeaderLine(header, "source-language"),
            diagnostics);
        ValidateLanguageTag(
            "target-language",
            header.TargetLanguage,
            HeaderLine(header, "target-language"),
            diagnostics);

        if ((document.SpecVersion == CliffVersion.V1_2 || header.VariantTag.Length > 0) &&
            !CliffVocabulary.VariantTags.Contains(header.VariantTag))
        {
            diagnostics.Add(CliffDiagnostic.Error(
                CliffDiagnosticCodes.InvalidTag,
                $"variant: invalid tag '{header.VariantTag}'; allowed: {Allowed(CliffVocabulary.VariantTags)}.",
                HeaderLine(header, "variant")));
        }

        bool modern = document.SpecVersion == CliffVersion.V1_2;
        var groups = document.GroupIndex();
        if (modern)
        {
            diagnostics.AddRange(document.InspectIdentity().Conflicts);
            foreach (string tag in new[] { header.SourceLanguage, header.TargetLanguage })
            {
                if (tag.Length > 0 && !CliffLanguageTag.Registered(tag))
                {
                    diagnostics.Add(CliffDiagnostic.Error(CliffDiagnosticCodes.InvalidLanguage, $"Invalid language tag {tag}."));
                }
            }
            CheckDeclaration(header.Format, header.Operations, 0, 1, diagnostics);
        }
        else
        {
            CheckIcu("title", header.Title, HeaderLine(header, "title"), diagnostics);
            CheckIcu("info", header.Info, HeaderLine(header, "info"), diagnostics);
            CheckIcu("standard", header.Standard, HeaderLine(header, "standard"), diagnostics);
            CheckIcu("version", header.Version, HeaderLine(header, "version"), diagnostics);
            foreach (string dependency in header.Dependencies)
            {
                CheckIcu("dependency", dependency, HeaderLine(header, "dependency"), diagnostics);
            }

            foreach (KeyValuePair<string, string> extension in header.Extensions)
            {
                CheckIcu(extension.Key, extension.Value, HeaderLine(header, extension.Key), diagnostics);
            }

        }
        AddExtensionWarnings(header.Extensions, null, "header", diagnostics, header);

        IReadOnlyCollection<string> allowedTypes = header.VariantTag == "glossary"
            ? CliffVocabulary.GlossaryTypes
            : CliffVocabulary.TypeTags;
        var seenPaths = new HashSet<string>(StringComparer.Ordinal);
        var seenEntryIds = new Dictionary<string, (int Line, string Source, string GroupPath)>(StringComparer.Ordinal);

        foreach (CliffGroup group in document.Groups)
        {
            if (!modern && !seenPaths.Add(group.Path))
            {
                diagnostics.Add(CliffDiagnostic.Error(
                    CliffDiagnosticCodes.DuplicateGroup,
                    $"Section path '[{group.Path}]' is declared more than once.",
                    group.Line));
            }

            if (modern)
            {
                CheckDeclaration(group.Format, group.Operations, group.Emotions.Count, group.Line, diagnostics);
            }
            else
            {
                CheckIcu("context", group.Context, group.Line, diagnostics);
            }

            if (group.Type is not null)
            {
                ValidateTag(
                    "type",
                    group.Type,
                    group.Line,
                    allowedTypes,
                    diagnostics,
                    IsGlossaryNonTermType(header, group.Type));
            }

            foreach (string emotion in group.Emotions)
            {
                ValidateTag("emotion", emotion, group.Line, CliffVocabulary.EmotionTags, diagnostics);
            }

            ValidateGroupPath(group.Path, group.Line, diagnostics);
            if (group.MaxWidth is <= 0)
            {
                diagnostics.Add(CliffDiagnostic.Error(
                    CliffDiagnosticCodes.InvalidInteger,
                    "max-width must be a positive integer.",
                    group.Line));
            }

            AddExtensionWarnings(group.Extensions, group.Line, "group", diagnostics);
            if (!modern)
            {
                CheckExtensionIcu(group.Extensions, group.Line, diagnostics);
            }

            foreach (CliffEntry entry in group.Entries)
            {
                var resolved = document.Resolve(group, entry, groups);
                if (modern)
                {
                    CheckDeclaration(entry.Format, entry.Operations, entry.Emotions.Count, entry.Line, diagnostics);
                }
                else if (seenEntryIds.TryGetValue(entry.Id, out (int Line, string Source, string GroupPath) firstEntry))
                {
                    string currentCanonicalId = $"{header.Namespace}.{header.Clan}.{group.Path}.{entry.Id}";
                    string firstCanonicalId = $"{header.Namespace}.{header.Clan}.{firstEntry.GroupPath}.{entry.Id}";
                    string currentText = Truncate(entry.Source);
                    string firstText = Truncate(firstEntry.Source);
                    diagnostics.Add(CliffDiagnostic.Error(
                        CliffDiagnosticCodes.DuplicateEntryId,
                        $"Entry id '<{entry.Id}>' at line {entry.Line} in group '[{group.Path}]' (source '{currentText}') duplicates line {firstEntry.Line} in group '[{firstEntry.GroupPath}]' (source '{firstText}'); canonical IDs '{currentCanonicalId}' and '{firstCanonicalId}'.",
                        entry.Line));
                }
                else
                {
                    seenEntryIds.Add(entry.Id, (entry.Line, entry.Source, group.Path));
                }

                ValidateName("entry id", entry.Id, entry.Line, diagnostics);
                if (entry.MaxWidth is <= 0)
                {
                    diagnostics.Add(CliffDiagnostic.Error(
                        CliffDiagnosticCodes.InvalidInteger,
                        $"Entry '<{entry.Id}>' max-width must be a positive integer.",
                        entry.Line));
                }

                if (!entry.HasSource)
                {
                    diagnostics.Add(CliffDiagnostic.Error(
                        CliffDiagnosticCodes.RequiredField,
                        $"Entry '<{entry.Id}>' requires a source field.",
                        entry.Line));
                }

                string? status = entry.Status;
                if (string.IsNullOrEmpty(status))
                {
                    diagnostics.Add(CliffDiagnostic.Error(
                        CliffDiagnosticCodes.RequiredField,
                        $"Entry '<{entry.Id}>' requires a status field.",
                        entry.Line));
                }
                else if (!CliffVocabulary.StatusTags.Contains(status))
                {
                    ValidateTag("status", status!, entry.Line, CliffVocabulary.StatusTags, diagnostics);
                }

                string? type = resolved.Type;
                if (string.IsNullOrEmpty(type))
                {
                    diagnostics.Add(CliffDiagnostic.Error(
                        CliffDiagnosticCodes.RequiredField,
                        $"Entry '<{entry.Id}>' requires a type, directly or from its group.",
                        entry.Line));
                }
                else if (entry.Type is not null)
                {
                    ValidateTag(
                        "type",
                        entry.Type,
                        entry.Line,
                        allowedTypes,
                        diagnostics,
                        IsGlossaryNonTermType(header, entry.Type));
                }

                Collection<string> emotions = entry.Emotions.Count > 0 ? entry.Emotions : group.Emotions;
                foreach (string emotion in emotions)
                {
                    ValidateTag("emotion", emotion, entry.Line, CliffVocabulary.EmotionTags, diagnostics);
                }

                if (!string.IsNullOrEmpty(status) &&
                    status != "initial" &&
                    (modern ? entry.Target is null : string.IsNullOrEmpty(entry.Target)))
                {
                    diagnostics.Add(CliffDiagnostic.Error(
                        CliffDiagnosticCodes.TargetRequired,
                        $"Entry '<{entry.Id}>' has status '{status}' but no target.",
                        entry.Line));
                }
                else if (status == "initial" && !(modern ? entry.Target is null : string.IsNullOrEmpty(entry.Target)))
                {
                    diagnostics.Add(CliffDiagnostic.Warning(
                        CliffDiagnosticCodes.StatusConsistency,
                        $"Entry '<{entry.Id}>' has status 'initial' but a target.",
                        entry.Line));
                }

                if (modern)
                {
                    foreach (string? value in new[] { entry.Source, entry.Target })
                    {
                        if (value is null)
                        {
                            continue;
                        }

                        string? code = CliffIcuSyntax.CheckDeclared(resolved.Format!, value);
                        if (code is not null)
                        {
                            diagnostics.Add(CliffDiagnostic.Error(code, $"Invalid {resolved.Format} message in <{entry.Id}>.", entry.Line));
                        }
                    }
                }
                else
                {
                    CheckIcu("source", entry.Source, entry.Line, diagnostics);
                    CheckIcu("target", entry.Target, entry.Line, diagnostics);
                    CheckIcu("context", entry.Context, entry.Line, diagnostics);
                    CheckIcu("reviewer", entry.Reviewer, entry.Line, diagnostics);
                    foreach (string reference in entry.References)
                    {
                        CheckIcu("reference", reference, entry.Line, diagnostics);
                    }

                }
                if (header.VariantTag == "glossary" &&
                    (modern ? entry.Target is null : string.IsNullOrEmpty(entry.Target)) &&
                    status == "initial")
                {
                    diagnostics.Add(CliffDiagnostic.Warning(
                        CliffDiagnosticCodes.TargetRequired,
                        $"Glossary entry '<{entry.Id}>' has no target.",
                        entry.Line));
                }

                AddExtensionWarnings(entry.Extensions, entry.Line, "entry", diagnostics);
                if (!modern)
                {
                    CheckExtensionIcu(entry.Extensions, entry.Line, diagnostics);
                }

                if (options.CheckWidth)
                {
                    CheckWidth(entry, resolved.MaxWidth, resolved.Format, options, diagnostics);
                }
            }
        }

        if ((modern || header.VariantTag != "glossary") &&
            !document.Groups.Any(group => group.Entries.Count > 0))
        {
            diagnostics.Add(CliffDiagnostic.Error(
                CliffDiagnosticCodes.RequiredField,
                "A standard document must contain at least one entry.",
                1));
        }

        diagnostics.AddRange(CheckLayout(document, options.CheckLayout));
        if (options.CheckStyle)
        {
            CheckStyle(document, diagnostics);
        }

        return diagnostics;
    }

    private static void RequireHeaderField(
        CliffHeader header,
        string key,
        string value,
        List<CliffDiagnostic> diagnostics)
    {
        if (value.Length == 0)
        {
            diagnostics.Add(CliffDiagnostic.Error(
                CliffDiagnosticCodes.RequiredField,
                $"Missing required header field '{key}'.",
                HeaderLine(header, key)));
        }
    }

    private static int? HeaderLine(CliffHeader header, string key)
    {
        return header.Lines.TryGetValue(key, out int line) ? line : null;
    }

    private static void ValidateTag(
        string key,
        string value,
        int? line,
        IReadOnlyCollection<string> allowed,
        List<CliffDiagnostic> diagnostics,
        bool warningOnly = false)
    {
        if (allowed.Contains(value))
        {
            return;
        }

        string message = $"{key}: invalid tag '{value}'; allowed: {Allowed(allowed)}.";
        diagnostics.Add(warningOnly
            ? CliffDiagnostic.Warning(CliffDiagnosticCodes.InvalidTag, message, line)
            : CliffDiagnostic.Error(CliffDiagnosticCodes.InvalidTag, message, line));
    }

    private static bool IsGlossaryNonTermType(CliffHeader header, string? type)
    {
        return header.VariantTag == "glossary" &&
               type is not null &&
               CliffVocabulary.TypeTags.Contains(type) &&
               !CliffVocabulary.GlossaryTypes.Contains(type);
    }

    private static string Allowed(IReadOnlyCollection<string> values)
    {
        return string.Join(", ", values.OrderBy(value => value, StringComparer.Ordinal));
    }

    private static void ValidateName(
        string key,
        string value,
        int? line,
        List<CliffDiagnostic> diagnostics)
    {
        if (value.Length > 0 && !CliffIdentifier.IsValidName(value))
        {
            diagnostics.Add(CliffDiagnostic.Error(
                CliffDiagnosticCodes.InvalidName,
                $"{key}: '{value}' is not a valid name.",
                line));
        }
    }

    private static void ValidateLanguageTag(
        string key,
        string value,
        int? line,
        List<CliffDiagnostic> diagnostics)
    {
        if (value.Length > 0 && !CliffLanguageTag.IsValid(value))
        {
            diagnostics.Add(CliffDiagnostic.Error(
                CliffDiagnosticCodes.InvalidLanguage,
                $"{key}: '{value}' is not a plausible BCP 47 language tag.",
                line));
        }
    }

    private static void ValidateGroupPath(
        string path,
        int line,
        List<CliffDiagnostic> diagnostics)
    {
        string[] segments = path.Split('.');
        if (segments.Length == 0 || segments.Any(segment => segment.Length == 0))
        {
            diagnostics.Add(CliffDiagnostic.Error(
                CliffDiagnosticCodes.InvalidName,
                $"Section path '[{path}]' is not a valid group path.",
                line));
            return;
        }

        foreach (string segment in segments)
        {
            if (!CliffIdentifier.IsValidName(segment))
            {
                diagnostics.Add(CliffDiagnostic.Error(
                    CliffDiagnosticCodes.InvalidName,
                    $"Section path segment '{segment}' is not a valid name.",
                    line));
            }
        }
    }

    private static string Truncate(string value)
    {
        return value.Length <= 60 ? value : value[..60] + "...";
    }

    private static void AddExtensionWarnings(
        IDictionary<string, string> extensions,
        int? line,
        string scope,
        List<CliffDiagnostic> diagnostics,
        CliffHeader? header = null)
    {
        foreach (string key in extensions.Keys.OrderBy(key => key, StringComparer.Ordinal))
        {
            int? fieldLine = header is not null ? HeaderLine(header, key) : line;
            diagnostics.Add(CliffDiagnostic.Warning(
                CliffDiagnosticCodes.UnknownField,
                $"Unknown {scope} extension field '{key}' is ignored.",
                fieldLine));
        }
    }

    private static void CheckExtensionIcu(
        IDictionary<string, string> extensions,
        int? line,
        List<CliffDiagnostic> diagnostics)
    {
        foreach (KeyValuePair<string, string> pair in extensions)
        {
            CheckIcu(pair.Key, pair.Value, line, diagnostics);
        }
    }

    private static void CheckIcu(
        string key,
        string? text,
        int? line,
        List<CliffDiagnostic> diagnostics)
    {
        if (text is null || text.Length == 0 ||
            (text.IndexOf('{') < 0 && text.IndexOf('}') < 0))
        {
            return;
        }

        int depth = 0;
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
                if (depth < 0)
                {
                    diagnostics.Add(CliffDiagnostic.Error(
                        CliffDiagnosticCodes.IcuBraceBalance,
                        $"{key}: unmatched closing brace '}}' inside a string.",
                        line));
                    return;
                }
            }
        }

        if (depth != 0)
        {
            diagnostics.Add(CliffDiagnostic.Error(
                CliffDiagnosticCodes.IcuBraceBalance,
                $"{key}: unbalanced ICU braces, {depth} unclosed '{{'.",
                line));
            return;
        }

        string? malformed = CliffIcuSyntax.FindError(text);
        if (malformed is not null)
        {
            diagnostics.Add(CliffDiagnostic.Error(
                CliffDiagnosticCodes.IcuMalformed,
                $"{key}: {malformed}.",
                line));
        }
    }

    public static List<CliffDiagnostic> ValidateProject(
        IEnumerable<CliffDocument> documents,
        CliffValidateOptions options)
    {
        Guard.NotNull(documents, nameof(documents));
        Guard.NotNull(options, nameof(options));

        var all = new List<CliffDiagnostic>();
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (CliffDocument document in documents)
        {
            all.AddRange(Validate(document, options));

            foreach (CliffGroup group in document.Groups)
            {
                foreach (CliffEntry entry in group.Entries)
                {
                    string canonical = $"{document.Header.Namespace}.{document.Header.Clan}.{group.Path}.{entry.Id}";
                    string projectKey = $"{document.Header.TargetLanguage.ToLowerInvariant()}\u001F{canonical}";
                    string path = document.Path ?? "(in-memory)";
                    if (seen.TryGetValue(projectKey, out string? previousPath))
                    {
                        all.Add(CliffDiagnostic.Error(
                            CliffDiagnosticCodes.DuplicateCanonicalId,
                            $"Canonical ID '{canonical}' is already used for target language '{document.Header.TargetLanguage}' in '{previousPath}'.",
                            entry.Line));
                    }
                    else
                    {
                        seen.Add(projectKey, path);
                    }
                }
            }
        }

        return all;
    }

    private static void CheckDeclaration(string? format, IDictionary<string, string> ops, int count, int line,
        List<CliffDiagnostic> diagnostics)
    {
        if (format is not (null or "plain" or "mf1" or "mf2") ||
            (ops.TryGetValue("emotion", out string? op) && op != "clear" && count == 0))
        {
            diagnostics.Add(CliffDiagnostic.Error(CliffDiagnosticCodes.InvalidTag, "Invalid local declaration.", line));
        }
    }

    private static void CheckWidth(
        CliffEntry entry,
        int? maxWidth,
        string? format,
        CliffValidateOptions options,
        List<CliffDiagnostic> diagnostics)
    {
        if (maxWidth is null || entry.Target is null)
        {
            return;
        }

        if (format is not null && (format != "plain" || entry.Target.Contains('\t')))
        {
            diagnostics.Add(CliffDiagnostic.Warning("width.incomplete", "Width requires rendered samples and a tab policy.", entry.Line));
            return;
        }
        int cells = format == "plain" ? entry.Target.Split('\r', '\n').Max(CliffDisplayWidth.Cells)
            : CliffIcuWidth.MaxCells(entry.Target, options.IcuArguments);
        if (cells > maxWidth.Value)
        {
            diagnostics.Add(CliffDiagnostic.Warning(
                CliffDiagnosticCodes.Width,
                $"Entry '<{entry.Id}>' target is {cells} cells wide, exceeding max-width {maxWidth.Value}.",
                entry.Line));
        }
    }

    private static IEnumerable<CliffDiagnostic> CheckLayout(
        CliffDocument document,
        bool asErrors)
    {
        if (document.Path is null ||
            document.Header.Clan.Length == 0 ||
            document.Header.TargetLanguage.Length == 0)
        {
            yield break;
        }

        string? fullPath;
        try
        {
            fullPath = Path.GetFullPath(document.Path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException
                                              or PathTooLongException)
        {
            yield break;
        }

        string stem = Path.GetFileNameWithoutExtension(fullPath);
        string? parent = Path.GetFileName(Path.GetDirectoryName(fullPath));
        string target = document.Header.TargetLanguage;
        string clan = document.Header.Clan;

        if (parent is not null && LanguageDirectoryPattern.IsMatch(parent))
        {
            if (!string.Equals(parent, target, StringComparison.OrdinalIgnoreCase))
            {
                yield return LayoutDiagnostic(
                    asErrors,
                    $"Folder layout mismatch: directory '{parent}' does not match target-language '{target}'.");
            }

            if (!string.Equals(stem, clan, StringComparison.Ordinal))
            {
                yield return LayoutDiagnostic(
                    asErrors,
                    $"Folder layout mismatch: file name '{stem}' does not match clan '{clan}'.");
            }
        }

        int dot = stem.IndexOf('.');
        if (dot <= 0)
        {
            yield break;
        }

        string fileClan = stem[..dot];
        string fileLanguage = stem[(dot + 1)..];
        if (!LanguageDirectoryPattern.IsMatch(fileLanguage))
        {
            yield break;
        }

        if (!string.Equals(fileClan, clan, StringComparison.Ordinal) ||
            !string.Equals(fileLanguage, target, StringComparison.OrdinalIgnoreCase))
        {
            yield return LayoutDiagnostic(
                asErrors,
                $"Flat layout mismatch: '{stem}.cliff' does not match clan '{clan}' and target-language '{target}'.");
        }
    }

    private static CliffDiagnostic LayoutDiagnostic(bool asErrors, string message)
    {
        return asErrors
            ? CliffDiagnostic.Error(CliffDiagnosticCodes.LayoutMismatch, message)
            : CliffDiagnostic.Warning(CliffDiagnosticCodes.LayoutMismatch, message);
    }

    private static void CheckStyle(
        CliffDocument document,
        List<CliffDiagnostic> diagnostics)
    {
        NoteStyleIdentifier("namespace", document.Header.Namespace, 0, diagnostics);
        NoteStyleIdentifier("clan", document.Header.Clan, 0, diagnostics);

        foreach (CliffGroup group in document.Groups)
        {
            foreach (string segment in group.Path.Split('.'))
            {
                NoteStyleIdentifier("group segment", segment, group.Line, diagnostics);
            }

            foreach (CliffEntry entry in group.Entries)
            {
                NoteStyleIdentifier("entry id", entry.Id, entry.Line, diagnostics);
            }
        }

        if (document.SourceText is not null)
        {
            string[] lines = document.SourceText.Split('\n');
            for (int index = 0; index < lines.Length; index++)
            {
                string line = lines[index].TrimEnd();
                if (line.Length == 0 || line.TrimStart().StartsWith('#'))
                {
                    continue;
                }

                char first = line.TrimStart()[0];
                if (first is not ('[' or '<' or '"' or '\'') && UsesEqualsSeparator(line))
                {
                    diagnostics.Add(CliffDiagnostic.Warning(
                        CliffDiagnosticCodes.Style,
                        "Line uses '=' as its field separator; the style guide recommends ':'.",
                        index + 1));
                }

                if (line[^1] is ',' or ';')
                {
                    diagnostics.Add(CliffDiagnostic.Warning(
                        CliffDiagnosticCodes.Style,
                        $"Line ends with a '{line[^1]}' terminator; the style guide recommends omitting it.",
                        index + 1));
                }
            }
        }
    }

    private static bool UsesEqualsSeparator(string line)
    {
        char? quote = null;
        bool escaped = false;
        foreach (char character in line)
        {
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
            else if (character is ':' or '=')
            {
                return character == '=';
            }
        }

        return false;
    }

    private static void NoteStyleIdentifier(
        string kind,
        string value,
        int line,
        List<CliffDiagnostic> diagnostics)
    {
        if (value.Length == 0 ||
            StyleKebabPattern.IsMatch(value) ||
            StylePascalPattern.IsMatch(value) ||
            PositionalNamePattern.IsMatch(value))
        {
            return;
        }

        diagnostics.Add(CliffDiagnostic.Warning(
            CliffDiagnosticCodes.Style,
            $"{kind} '{value}' is valid CLIFF but does not follow the style guide (recommended: kebab-case or PascalCase, not mixed).",
            line > 0 ? line : null));
    }
}
