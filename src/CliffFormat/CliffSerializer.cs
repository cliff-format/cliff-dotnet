using System.Globalization;
using System.Text;

namespace CliffFormat;

internal static class CliffSerializer
{
    public static string Serialize(CliffDocument document, CliffSerializeOptions options)
    {
        Guard.NotNull(document, nameof(document));
        Guard.NotNull(options, nameof(options));

        if (!document.SpecVersion.IsSupported)
        {
            throw new CliffFormatException(
                $"Cannot serialize CLIFF {document.SpecVersion}; only 1.0, 1.1 and 1.2 are supported.",
                1,
                code: CliffDiagnosticCodes.UnsupportedVersion);
        }

        CliffVersion version = options.PreserveDeclaredVersion
            ? document.SpecVersion
            : CliffVersion.Current;
        bool modern = document.SpecVersion == CliffVersion.V1_2;
        if (!modern && version == CliffVersion.V1_2)
        {
            throw new CliffFormatException("Explicit message migration is required.");
        }
        CliffParser.CheckLegacyNames(document);
        CliffDiagnostic? error = Cliff.Validate(document, new CliffValidateOptions { CheckWidth = false })
            .FirstOrDefault(i => i.Severity == CliffSeverity.Error);
        if (error is not null)
        {
            throw new CliffFormatException(error.Message, error.Line ?? 1, code: error.Code);
        }

        var lines = new List<string> { $"CLIFF {version}" };
        CliffHeader header = document.Header;
        string Quote(string value) => modern ? CliffString.QuoteExact(value) : CliffString.Quote(value);

        lines.Add($"namespace: {header.Namespace}");
        lines.Add($"clan: {header.Clan}");
        lines.Add($"source-language: {header.SourceLanguage}");
        lines.Add($"target-language: {header.TargetLanguage}");

        if (header.Version is not null)
        {
            lines.Add($"version: {Quote(header.Version)}");
        }

        if (header.VariantTag == "glossary")
        {
            lines.Add("variant: glossary");
        }
        else if (!string.IsNullOrEmpty(header.VariantTag) && header.VariantTag != "standard")
        {
            lines.Add($"variant: {header.VariantTag}");
        }

        void Field(IDictionary<string, string> ops, string key, string? value)
        {
            ops.TryGetValue(key, out string? op);
            if (!modern && (op is not null || (key == "format" && value is not null)))
            {
                throw new CliffFormatException("Cannot write 1.2 declarations in a legacy document.");
            }

            if (op == "clear" && value is null)
            {
                lines.Add(key + "::");
            }
            else if (op == "clear" || (op is not null && value is null))
            {
                throw new CliffFormatException($"Conflicting declaration for {key}.");
            }
            else if (value is not null)
            {
                lines.Add(key + (op == "replace" ? ":: " : ": ") + value);
            }
        }
        Field(header.Operations, "format", header.Format);
        if (header.Title is not null)
        {
            lines.Add("title" + ": " + Quote(header.Title));
        }

        if (header.Info is not null)
        {
            lines.Add("info" + ": " + Quote(header.Info));
        }

        if (header.Standard is not null)
        {
            lines.Add("standard" + ": " + Quote(header.Standard));
        }

        if (header.Dependencies.Count == 0 && header.Operations.ContainsKey("dependency"))
        {
            lines.Add("dependency: []");
        }
        else
        {
            AppendList(lines, "dependency", header.Dependencies, Quote);
        }

        AppendExtensions(lines, header.Extensions, modern);

        foreach (CliffGroup group in document.Groups)
        {
            lines.Add(string.Empty);
            lines.Add($"[{group.Path}]");
            Field(group.Operations, "format", group.Format);
            Field(group.Operations, "context", group.Context is null ? null : Quote(group.Context));
            Field(group.Operations, "type", group.Type);
            Field(group.Operations, "emotion", group.Emotions.Count == 0 ? null : "[" + string.Join(", ", group.Emotions) + "]");
            Field(group.Operations, "max-width", group.MaxWidth?.ToString(CultureInfo.InvariantCulture));
            AppendExtensions(lines, group.Extensions, modern);

            foreach (CliffEntry entry in group.Entries)
            {
                lines.Add(string.Empty);
                lines.Add($"<{entry.Id}>");
                Field(entry.Operations, "format", entry.Format);
                if (entry.HasSource)
                {
                    lines.Add($"source: {Quote(entry.Source)}");
                }

                if (entry.Target is not null)
                {
                    lines.Add($"target: {Quote(entry.Target)}");
                }

                Field(entry.Operations, "type", entry.Type);
                Field(entry.Operations, "emotion", entry.Emotions.Count == 0 ? null : "[" + string.Join(", ", entry.Emotions) + "]");
                AppendTag(lines, "status", entry.Status);
                Field(entry.Operations, "context", entry.Context is null ? null : Quote(entry.Context));
                Field(entry.Operations, "max-width", entry.MaxWidth?.ToString(CultureInfo.InvariantCulture));
                if (entry.References.Count == 0 && entry.Operations.ContainsKey("reference"))
                {
                    lines.Add("reference: []");
                }
                else
                {
                    AppendList(lines, "reference", entry.References, Quote);
                }

                if (entry.Reviewer is not null)
                {
                    lines.Add("reviewer" + ": " + Quote(entry.Reviewer));
                }

                AppendExtensions(lines, entry.Extensions, modern);
            }
        }

        var builder = new StringBuilder();
        foreach (string line in lines)
        {
            builder.Append(line);
            builder.Append('\n');
        }

        string output = builder.ToString();
        Cliff.Parse(output);
        return output;
    }

    private static void AppendTag(List<string> lines, string key, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            lines.Add($"{key}: {value}");
        }
    }

    private static void AppendList(
        List<string> lines,
        string key,
        IEnumerable<string> values,
        Func<string, string> quote)
    {
        if (!values.Any())
        {
            return;
        }

        IEnumerable<string> items = values.Select(quote);
        lines.Add($"{key}: [{string.Join(", ", items)}]");
    }

    private static void AppendExtensions(
        List<string> lines,
        IDictionary<string, string> extensions, bool modern)
    {
        foreach (KeyValuePair<string, string> pair in extensions.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!pair.Key.StartsWith("x-", StringComparison.Ordinal) ||
                !CliffIdentifier.IsValidName(pair.Key))
            {
                throw new ArgumentException(
                    $"The extension key '{pair.Key}' is not an 'x-' name.",
                    nameof(extensions));
            }

            string value = pair.Value ?? string.Empty;
            if (modern)
            {
                value = CliffParser.CanonicalExtension(value, 1, new CliffParseOptions());
            }
            else if (!CliffParser.IsValidExtensionValue(value, new CliffParseOptions()))
            {
                value = CliffString.Quote(value);
            }

            lines.Add($"{pair.Key}: {value}");
        }
    }
}
