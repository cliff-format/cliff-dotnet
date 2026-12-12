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
                $"Cannot serialize CLIFF {document.SpecVersion}; only 1.0 and 1.1 are supported.",
                1,
                code: CliffDiagnosticCodes.UnsupportedVersion);
        }

        CliffVersion version = options.PreserveDeclaredVersion
            ? document.SpecVersion
            : CliffVersion.Current;
        var lines = new List<string> { $"CLIFF {version}" };
        CliffHeader header = document.Header;

        lines.Add($"namespace: {header.Namespace}");
        lines.Add($"clan: {header.Clan}");
        lines.Add($"source-language: {header.SourceLanguage}");
        lines.Add($"target-language: {header.TargetLanguage}");

        if (header.Version is not null)
        {
            lines.Add($"version: {CliffString.Quote(header.Version)}");
        }

        if (header.VariantTag == "glossary")
        {
            lines.Add("variant: glossary");
        }
        else if (!string.IsNullOrEmpty(header.VariantTag) && header.VariantTag != "standard")
        {
            lines.Add($"variant: {header.VariantTag}");
        }

        AppendString(lines, "title", header.Title);
        AppendString(lines, "info", header.Info);
        AppendString(lines, "standard", header.Standard);
        AppendList(lines, "dependency", header.Dependencies, true);
        AppendExtensions(lines, header.Extensions);

        foreach (CliffGroup group in document.Groups)
        {
            lines.Add(string.Empty);
            lines.Add($"[{group.Path}]");
            AppendString(lines, "context", group.Context);
            AppendTag(lines, "type", group.Type);
            AppendTags(lines, "emotion", group.Emotions);
            AppendInteger(lines, "max-width", group.MaxWidth);
            AppendExtensions(lines, group.Extensions);

            foreach (CliffEntry entry in group.Entries)
            {
                lines.Add(string.Empty);
                lines.Add($"<{entry.Id}>");
                if (entry.Source.Length > 0)
                {
                    lines.Add($"source: {CliffString.Quote(entry.Source)}");
                }

                if (entry.Target is not null)
                {
                    lines.Add($"target: {CliffString.Quote(entry.Target)}");
                }

                AppendTag(lines, "type", entry.Type);
                AppendTags(lines, "emotion", entry.Emotions);
                AppendTag(lines, "status", entry.Status);
                AppendString(lines, "context", entry.Context);
                AppendInteger(lines, "max-width", entry.MaxWidth);
                AppendList(lines, "reference", entry.References, true);
                AppendString(lines, "reviewer", entry.Reviewer);
                AppendExtensions(lines, entry.Extensions);
            }
        }

        var builder = new StringBuilder();
        foreach (string line in lines)
        {
            builder.Append(line);
            builder.Append('\n');
        }

        return builder.ToString();
    }

    private static void AppendString(List<string> lines, string key, string? value)
    {
        if (value is not null)
        {
            lines.Add($"{key}: {CliffString.Quote(value)}");
        }
    }

    private static void AppendTag(List<string> lines, string key, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            lines.Add($"{key}: {value}");
        }
    }

    private static void AppendTags(List<string> lines, string key, IEnumerable<string> values)
    {
        if (values.Any())
        {
            lines.Add($"{key}: [{string.Join(", ", values)}]");
        }
    }

    private static void AppendList(
        List<string> lines,
        string key,
        IEnumerable<string> values,
        bool quoted)
    {
        if (!values.Any())
        {
            return;
        }

        IEnumerable<string> items = values.Select(value => quoted ? CliffString.Quote(value) : value);
        lines.Add($"{key}: [{string.Join(", ", items)}]");
    }

    private static void AppendInteger(List<string> lines, string key, int? value)
    {
        if (value is not null)
        {
            lines.Add($"{key}: {value.Value.ToString(CultureInfo.InvariantCulture)}");
        }
    }

    private static void AppendExtensions(
        List<string> lines,
        IDictionary<string, string> extensions)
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
            if (!CliffParser.IsValidExtensionValue(value, new CliffParseOptions()))
            {
                value = CliffString.Quote(value);
            }

            lines.Add($"{pair.Key}: {value}");
        }
    }
}
