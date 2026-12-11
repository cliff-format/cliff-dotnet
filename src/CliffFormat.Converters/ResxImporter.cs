using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace CliffFormat.Converters;

/// <summary>
///     Imports neutral and target-culture RESX files into a CLIFF document.
/// </summary>
public static class ResxImporter
{
    private static readonly Regex CulturePattern = new(
        "^[A-Za-z]{1,8}(?:-[A-Za-z0-9]{1,8})*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex QuotedReference = new(
        "\"((?:\\\\.|[^\"\\\\])*)\"",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    ///     Imports a neutral RESX and an optional target-culture RESX.
    /// </summary>
    /// <param name="neutralResx">
    ///     The neutral RESX XML.
    /// </param>
    /// <param name="targetResx">
    ///     The target-culture RESX XML, or <see langword="null" /> for source-only import.
    /// </param>
    /// <param name="options">
    ///     The header, key and comment settings.
    /// </param>
    /// <returns>
    ///     The imported document and import warnings.
    /// </returns>
    public static ResxImportResult Import(
        string neutralResx,
        string? targetResx = null,
        ResxImportOptions? options = null)
    {
        Guard.NotNull(neutralResx, nameof(neutralResx));
        options ??= new ResxImportOptions();
        ValidateOptions(options);

        if (string.IsNullOrWhiteSpace(options.TargetLanguage))
        {
            throw new ArgumentException(
                "A target language is required to build a CLIFF header.",
                nameof(options));
        }

        List<ResxEntry> neutral = ReadEntries(neutralResx);
        List<ResxEntry>? target = targetResx is null ? null : ReadEntries(targetResx);
        var diagnostics = new List<CliffDiagnostic>();
        var targetValues = new Dictionary<string, string>(StringComparer.Ordinal);

        if (target is not null)
        {
            foreach (ResxEntry entry in target)
            {
                if (targetValues.ContainsKey(entry.Name))
                {
                    throw new InvalidOperationException(
                        $"The target RESX contains the key '{entry.Name}' more than once.");
                }

                targetValues.Add(entry.Name, entry.Value);
            }
        }

        var document = new CliffDocument
        {
            Header = new CliffHeader
            {
                Namespace = options.Namespace,
                Clan = options.Clan,
                SourceLanguage = options.SourceLanguage,
                TargetLanguage = options.TargetLanguage!
            }
        };

        var groups = new Dictionary<string, CliffGroup>(StringComparer.Ordinal);
        var usedEntryIds = new HashSet<string>(StringComparer.Ordinal);
        var neutralKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (ResxEntry sourceEntry in neutral)
        {
            neutralKeys.Add(sourceEntry.Name);
            (string groupPath, string entryId) = ResolveKey(sourceEntry.Name, options, diagnostics);

            if (!groups.TryGetValue(groupPath, out CliffGroup? group))
            {
                group = new CliffGroup { Path = groupPath, Type = options.Type };
                groups.Add(groupPath, group);
                document.Groups.Add(group);
            }

            string uniqueId = MakeUnique(entryId, usedEntryIds);
            if (uniqueId != entryId)
            {
                diagnostics.Add(CliffDiagnostic.Warning(
                    CliffDiagnosticCodes.InvalidName,
                    $"Entry id '{entryId}' was already used; wrote '{uniqueId}'."));
            }

            string? targetValue = targetValues.TryGetValue(sourceEntry.Name, out string? value) &&
                                  value.Length > 0
                ? value
                : null;
            ResxMetadata metadata = options.ParseComments
                ? ParseComment(sourceEntry.Comment)
                : new ResxMetadata();

            var entry = new CliffEntry
            {
                Id = uniqueId,
                Source = sourceEntry.Value,
                Target = targetValue,
                Status = options.Status ??
                         (targetValue is null ? "initial" : metadata.Status ?? "translated"),
                Context = metadata.Context,
                MaxWidth = metadata.MaxWidth,
                Reviewer = metadata.Reviewer
            };

            if (metadata.Type is not null && metadata.Type != options.Type)
            {
                entry.Type = metadata.Type;
            }

            foreach (string emotion in metadata.Emotions)
            {
                entry.Emotions.Add(emotion);
            }

            foreach (string reference in metadata.References)
            {
                entry.References.Add(reference);
            }

            group.Entries.Add(entry);
        }

        if (target is not null)
        {
            foreach (ResxEntry targetEntry in target)
            {
                if (!neutralKeys.Contains(targetEntry.Name))
                {
                    diagnostics.Add(CliffDiagnostic.Warning(
                        CliffDiagnosticCodes.UnknownField,
                        $"Target key '{targetEntry.Name}' has no neutral value and was ignored."));
                }
            }
        }

        return new ResxImportResult(document, diagnostics);
    }

    /// <summary>
    ///     Imports a neutral RESX file and an optional target-culture RESX file.
    /// </summary>
    /// <param name="neutralPath">
    ///     The neutral RESX file path.
    /// </param>
    /// <param name="targetPath">
    ///     The target RESX file path, or <see langword="null" /> for source-only import.
    /// </param>
    /// <param name="options">
    ///     The header, key and comment settings. A missing target language is inferred
    ///     from the target file name.
    /// </param>
    /// <returns>
    ///     The imported document and import warnings.
    /// </returns>
    public static ResxImportResult ImportFiles(
        string neutralPath,
        string? targetPath = null,
        ResxImportOptions? options = null)
    {
        Guard.NotNullOrWhiteSpace(neutralPath, nameof(neutralPath));
        options ??= new ResxImportOptions();

        string neutral = ReadFile(neutralPath);
        string? target = targetPath is null ? null : ReadFile(targetPath);

        if (string.IsNullOrWhiteSpace(options.TargetLanguage) && targetPath is not null)
        {
            string? culture = InferCulture(targetPath);
            if (culture is not null)
            {
                options = options with { TargetLanguage = culture };
            }
        }

        return Import(neutral, target, options);
    }

    private static string ReadFile(string path)
    {
        try
        {
            return File.ReadAllText(
                path,
                new UTF8Encoding(false, true));
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            throw new InvalidOperationException($"Cannot read RESX file '{path}': {exception.Message}", exception);
        }
    }

    private static List<ResxEntry> ReadEntries(string xml)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(xml);
        }
        catch (XmlException exception)
        {
            throw new InvalidOperationException($"The RESX XML is malformed: {exception.Message}", exception);
        }

        var entries = new List<ResxEntry>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        XElement? root = document.Root;
        if (root is null)
        {
            return entries;
        }

        foreach (XElement data in root.Elements("data"))
        {
            string? name = (string?)data.Attribute("name");
            if (string.IsNullOrEmpty(name))
            {
                continue;
            }

            if (!names.Add(name!))
            {
                throw new InvalidOperationException($"The RESX contains the key '{name}' more than once.");
            }

            entries.Add(new ResxEntry(
                name!,
                data.Element("value")?.Value ?? string.Empty,
                data.Element("comment")?.Value));
        }

        return entries;
    }

    private static (string GroupPath, string EntryId) ResolveKey(
        string key,
        ResxImportOptions options,
        List<CliffDiagnostic> diagnostics)
    {
        string groupPath = options.Group;
        string entryId = key;

        if (options.KeyStyle == ResxKeyStyle.CanonicalId)
        {
            string[] segments = key.Split('.');
            if (segments.Length >= 2)
            {
                entryId = segments[segments.Length - 1];
                if (segments.Length >= 3)
                {
                    groupPath = string.Join(".", segments.Skip(2).Take(segments.Length - 3));
                }
            }
        }

        groupPath = NormalizePath(groupPath, options.Group, diagnostics);
        entryId = NormalizeName(entryId, "entry", "entry id", diagnostics);
        return (groupPath, entryId);
    }

    private static string NormalizePath(
        string path,
        string fallback,
        List<CliffDiagnostic> diagnostics)
    {
        string[] segments = path.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            return fallback;
        }

        return string.Join(".", segments.Select(segment =>
            NormalizeName(segment, "group", "group segment", diagnostics)));
    }

    private static string NormalizeName(
        string value,
        string fallback,
        string kind,
        List<CliffDiagnostic> diagnostics)
    {
        if (CliffIdentifier.IsValidName(value))
        {
            return value;
        }

        var builder = new StringBuilder(value.Length);
        bool previousWasHyphen = false;
        foreach (char character in value)
        {
            if (character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_')
            {
                builder.Append(character);
                previousWasHyphen = false;
            }
            else if (!previousWasHyphen)
            {
                builder.Append('-');
                previousWasHyphen = true;
            }
        }

        string normalized = builder.ToString().Trim('-');
        if (normalized.Length == 0)
        {
            normalized = fallback;
        }

        diagnostics.Add(CliffDiagnostic.Warning(
            CliffDiagnosticCodes.InvalidName,
            $"RESX {kind} '{value}' was normalized to '{normalized}'."));
        return normalized;
    }

    private static string MakeUnique(string candidate, HashSet<string> used)
    {
        if (used.Add(candidate))
        {
            return candidate;
        }

        for (int suffix = 2; ; suffix++)
        {
            string next = $"{candidate}-{suffix}";
            if (used.Add(next))
            {
                return next;
            }
        }
    }

    private static ResxMetadata ParseComment(string? comment)
    {
        var metadata = new ResxMetadata();
        if (string.IsNullOrWhiteSpace(comment))
        {
            return metadata;
        }

        foreach (KeyValuePair<string, string> pair in ResxMetadataComment.Read(comment!))
        {
            string value = pair.Value;
            switch (pair.Key)
            {
                case "type":
                    metadata.Type = value;
                    break;
                case "status":
                    metadata.Status = value;
                    break;
                case "context":
                    metadata.Context = value;
                    break;
                case "max-width":
                    if (int.TryParse(value, out int width) && width > 0)
                    {
                        metadata.MaxWidth = width;
                    }

                    break;
                case "emotion":
                    metadata.Emotions.AddRange(ParseBracketList(value));
                    break;
                case "reference":
                    metadata.References.AddRange(ParseReferences(value));
                    break;
                case "reviewer":
                    metadata.Reviewer = value;
                    break;
            }
        }

        return metadata;
    }

    private static List<string> ParseBracketList(string value)
    {
        string text = value.Trim();
        if (text.StartsWith('[') && text.EndsWith(']'))
        {
            text = text.Substring(1, text.Length - 2);
        }

        return text
            .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(item => item.Trim())
            .ToList();
    }

    private static List<string> ParseReferences(string value)
    {
        var references = new List<string>();
        foreach (Match match in QuotedReference.Matches(value))
        {
            try
            {
                references.Add(CliffString.Unescape(match.Groups[1].Value, '"'));
            }
            catch (FormatException)
            {
                references.Add(match.Groups[1].Value);
            }
        }

        return references;
    }

    private static string? InferCulture(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        int separator = name.LastIndexOf('.');
        if (separator < 0)
        {
            return null;
        }

        string culture = name.Substring(separator + 1);
        return CulturePattern.IsMatch(culture) ? culture : null;
    }

    private static void ValidateOptions(ResxImportOptions options)
    {
        if (!CliffIdentifier.IsValidName(options.Namespace))
        {
            throw new ArgumentException($"Invalid namespace '{options.Namespace}'.", nameof(options));
        }

        if (!CliffIdentifier.IsValidName(options.Clan))
        {
            throw new ArgumentException($"Invalid clan '{options.Clan}'.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.SourceLanguage))
        {
            throw new ArgumentException("A source language is required.", nameof(options));
        }

        if (!CliffIdentifier.IsValidTag(options.Type))
        {
            throw new ArgumentException($"Invalid default type '{options.Type}'.", nameof(options));
        }

        if (options.Status is not null && !CliffIdentifier.IsValidTag(options.Status))
        {
            throw new ArgumentException($"Invalid status '{options.Status}'.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.Group) ||
            NormalizePath(options.Group, options.Group, []) != options.Group)
        {
            throw new ArgumentException($"Invalid group path '{options.Group}'.", nameof(options));
        }
    }

    private sealed record ResxEntry(string Name, string Value, string? Comment);

    private sealed class ResxMetadata
    {
        public string? Type { get; set; }
        public string? Status { get; set; }
        public string? Context { get; set; }
        public int? MaxWidth { get; set; }
        public List<string> Emotions { get; } = [];
        public List<string> References { get; } = [];
        public string? Reviewer { get; set; }
    }
}
