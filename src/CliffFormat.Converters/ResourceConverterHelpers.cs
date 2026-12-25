using System.Text;

namespace CliffFormat.Converters;

internal static class ResourceConverterHelpers
{
    public static IReadOnlyList<ResourceEntry> Entries(
        CliffDocument document,
        ResourceWriteOptions options)
    {
        var entries = new List<ResourceEntry>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (CliffGroup group in document.Groups)
        {
            foreach (CliffEntry entry in group.Entries)
            {
                string key = options.KeyStyle == ResourceKeyStyle.CanonicalId
                    ? $"{document.Header.Namespace}.{document.Header.Clan}.{group.Path}.{entry.Id}"
                    : entry.Id;
                if (!keys.Add(key))
                {
                    throw new InvalidOperationException(
                        $"The resource key '{key}' is not unique for the selected key style.");
                }

                var fields = document.Resolve(group, entry);
                entries.Add(new ResourceEntry(
                    key,
                    entry.Source,
                    entry.Target,
                    entry.Status,
                    fields.Type,
                    document.SpecVersion == CliffVersion.V1_2 ? fields.Context : entry.Context));
            }
        }

        return entries;
    }

    public static string Value(ResourceEntry entry, ResourceWriteOptions options)
    {
        return options.UseTarget
            ? entry.Target ?? entry.Source ?? string.Empty
            : entry.Source ?? entry.Target ?? string.Empty;
    }

    public static ResourceReadResult Create(
        ResourceReadOptions options,
        IEnumerable<ResourceEntry> entries)
    {
        var diagnostics = new List<CliffDiagnostic>();
        var document = new CliffDocument
        {
            Header = new CliffHeader
            {
                Namespace = NormalizeName(options.Namespace, "ns", "namespace", diagnostics),
                Clan = NormalizeName(options.Clan, "clan", "clan", diagnostics),
                SourceLanguage = options.SourceLanguage,
                TargetLanguage = options.TargetLanguage
            }
        };

        var groups = new Dictionary<string, CliffGroup>(StringComparer.Ordinal);
        var canonicalIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (ResourceEntry source in entries)
        {
            (string groupPath, string entryId) = ResolveKey(source.Key, options, diagnostics);
            if (!groups.TryGetValue(groupPath, out CliffGroup? group))
            {
                group = new CliffGroup
                {
                    Path = groupPath,
                    Type = options.Type,
                    Line = 0
                };
                groups.Add(groupPath, group);
                document.Groups.Add(group);
            }

            string canonicalId = $"{document.Header.Namespace}.{document.Header.Clan}.{groupPath}.{entryId}";
            if (!canonicalIds.Add(canonicalId))
            {
                int suffix = 2;
                string candidate = canonicalId;
                while (!canonicalIds.Add(candidate = $"{canonicalId}-{suffix++}"))
                {
                }

                entryId = $"{entryId}-{suffix - 1}";
                diagnostics.Add(CliffDiagnostic.Warning(
                    CliffDiagnosticCodes.InvalidName,
                    $"Resource key '{source.Key}' collided; imported as '{entryId}'."));
            }

            string? target = source.Target;
            var entry = new CliffEntry
            {
                Id = entryId,
                Line = 0,
                Source = source.Source ?? source.Target ?? string.Empty,
                Target = target,
                Type = source.Type ?? options.Type,
                Status = source.Status ?? options.Status ?? (target is null ? "initial" : "translated"),
                Context = source.Context
            };
            group.Entries.Add(entry);
        }

        return new ResourceReadResult(document, diagnostics);
    }

    private static (string Group, string Entry) ResolveKey(
        string key,
        ResourceReadOptions options,
        List<CliffDiagnostic> diagnostics)
    {
        string value = key.Trim();
        string prefix = $"{options.Namespace}.{options.Clan}.";
        if (value.StartsWith(prefix, StringComparison.Ordinal))
        {
            value = value.Substring(prefix.Length);
        }

        string[] segments = value.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
        string group;
        string entry;
        if (segments.Length == 0)
        {
            group = options.Group;
            entry = "entry";
        }
        else if (segments.Length == 1)
        {
            group = options.Group;
            entry = segments[0];
        }
        else
        {
            group = string.Join(".", segments.Take(segments.Length - 1));
            entry = segments[segments.Length - 1];
        }

        string groupPath = string.Join(".", group.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(segment => NormalizeName(segment, "group", $"group segment '{segment}'", diagnostics)));
        if (groupPath.Length == 0)
        {
            groupPath = "main";
        }

        return (groupPath, NormalizeName(entry, "entry", $"entry '{entry}'", diagnostics));
    }

    private static bool IsNameCharacter(char character)
    {
        return character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-';
    }

    private static string NormalizeName(
        string value,
        string fallback,
        string description,
        List<CliffDiagnostic> diagnostics)
    {
        if (CliffIdentifier.IsValidName(value))
        {
            return value;
        }

        var builder = new StringBuilder(value.Length);
        foreach (char character in value.Trim())
        {
            builder.Append(IsNameCharacter(character) ? character : '-');
        }

        string normalized = builder.ToString().Trim('-');
        while (normalized.Contains("--", StringComparison.Ordinal))
        {
            normalized = normalized.Replace("--", "-");
        }

        if (normalized.Length == 0)
        {
            normalized = fallback;
        }

        diagnostics.Add(CliffDiagnostic.Warning(
            CliffDiagnosticCodes.InvalidName,
            $"{description}: normalized '{value}' to '{normalized}'."));
        return normalized;
    }
}
