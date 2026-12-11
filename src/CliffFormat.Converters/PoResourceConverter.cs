using System.Text;

namespace CliffFormat.Converters;

/// <summary>Converts CLIFF and gettext PO files.</summary>
public sealed class PoResourceConverter : IResourceConverter
{
    /// <inheritdoc />
    public string FormatName => "po";

    /// <inheritdoc />
    public string FileExtension => ".po";

    /// <inheritdoc />
    public ResourceReadResult Read(string text, ResourceReadOptions options)
    {
        Guard.NotNull(text, nameof(text));
        Guard.NotNull(options, nameof(options));

        var entries = new List<ResourceEntry>();
        var current = new PoEntry();
        string currentField = string.Empty;
        ResourceReadOptions effective = options;
        bool sawPlural = false;

        foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0)
            {
                Flush(current, entries, effective);
                current = new PoEntry();
                currentField = string.Empty;
                continue;
            }

            if (line.StartsWith("#.", StringComparison.Ordinal))
            {
                string comment = line.Substring(2).Trim();
                if (comment.Contains(':'))
                {
                    int separator = comment.IndexOf(':');
                    string name = comment.Substring(0, separator).Trim();
                    string value = comment.Substring(separator + 1).Trim();
                    effective = name switch
                    {
                        "namespace" => effective with { Namespace = value },
                        "clan" => effective with { Clan = value },
                        "source-language" => effective with { SourceLanguage = value },
                        "target-language" => effective with { TargetLanguage = value },
                        _ => effective
                    };
                }

                continue;
            }

            if (line.StartsWith('#'))
            {
                if (line.StartsWith("#, fuzzy", StringComparison.Ordinal))
                {
                    current.Fuzzy = true;
                }

                continue;
            }

            if (line.StartsWith("msgctxt ", StringComparison.Ordinal))
            {
                current.Context = Unquote(line.Substring(8));
                currentField = "context";
                continue;
            }

            if (line.StartsWith("msgid ", StringComparison.Ordinal))
            {
                current.Id = Unquote(line.Substring(6));
                currentField = "id";
                continue;
            }

            if (line.StartsWith("msgstr ", StringComparison.Ordinal))
            {
                current.Target = Unquote(line.Substring(7));
                currentField = "target";
                continue;
            }

            if (line.StartsWith("msgid_plural", StringComparison.Ordinal) ||
                line.StartsWith("msgstr[", StringComparison.Ordinal))
            {
                sawPlural = true;
                currentField = string.Empty;
                continue;
            }

            if (line.StartsWith('"'))
            {
                string value = Unquote(line);
                switch (currentField)
                {
                    case "context":
                        current.Context += value;
                        break;
                    case "id":
                        current.Id += value;
                        break;
                    case "target":
                        current.Target += value;
                        break;
                }
            }
        }

        Flush(current, entries, effective);
        ResourceReadResult result = ResourceConverterHelpers.Create(effective, entries);
        if (!sawPlural)
        {
            return result;
        }

        var diagnostics = result.Diagnostics.ToList();
        diagnostics.Add(CliffDiagnostic.Warning(
            CliffDiagnosticCodes.UnsupportedFeature,
            "PO plural forms (msgid_plural / msgstr[n]) are not supported and were ignored."));
        return new ResourceReadResult(result.Document, diagnostics);
    }

    /// <inheritdoc />
    public string Write(CliffDocument document, ResourceWriteOptions? options = null)
    {
        Guard.NotNull(document, nameof(document));
        options ??= new ResourceWriteOptions();
        var builder = new StringBuilder();
        if (options.IncludeMetadata)
        {
            builder.AppendLineLf($"#. namespace: {document.Header.Namespace}");
            builder.AppendLineLf($"#. clan: {document.Header.Clan}");
            builder.AppendLineLf($"#. source-language: {document.Header.SourceLanguage}");
            builder.AppendLineLf($"#. target-language: {document.Header.TargetLanguage}");
        }

        builder.AppendLineLf("msgid \"\"");
        builder.AppendLineLf("msgstr \"\"");
        builder.AppendLineLf("\"Content-Type: text/plain; charset=UTF-8\\n\"");
        builder.AppendLf();

        foreach (ResourceEntry entry in ResourceConverterHelpers.Entries(document, options))
        {
            if (entry.Status == "initial" || entry.Target is null)
            {
                builder.AppendLineLf("#, fuzzy");
            }

            builder.AppendLineLf($"msgctxt {Quote(entry.Key)}");
            builder.AppendLineLf($"msgid {Quote(entry.Source ?? string.Empty)}");
            builder.AppendLineLf($"msgstr {Quote(entry.Target ?? string.Empty)}");
            builder.AppendLf();
        }

        return builder.ToString();
    }

    private static void Flush(PoEntry entry, List<ResourceEntry> entries, ResourceReadOptions options)
    {
        if (entry.Id.Length == 0 || entry.Id == string.Empty)
        {
            return;
        }

        string key = entry.Context.Length > 0 ? entry.Context : entry.Id;
        string? target = entry.Target.Length == 0 ? null : entry.Target;
        string status = entry.Fuzzy || target is null ? "initial" : "translated";
        entries.Add(new ResourceEntry(key, entry.Id, target, status));
    }

    private static string Quote(string value)
    {
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r")
            .Replace("\t", "\\t") + "\"";
    }

    private static string Unquote(string value)
    {
        value = value.Trim();
        if (value.Length < 2 || value[0] != '"' || value[value.Length - 1] != '"')
        {
            return value;
        }

        var builder = new StringBuilder(value.Length - 2);
        for (int index = 1; index < value.Length - 1; index++)
        {
            char character = value[index];
            if (character != '\\' || index + 1 >= value.Length - 1)
            {
                builder.Append(character);
                continue;
            }

            char escaped = value[++index];
            builder.Append(escaped switch
            {
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                _ => escaped
            });
        }

        return builder.ToString();
    }

    private sealed class PoEntry
    {
        public string Context { get; set; } = string.Empty;
        public string Id { get; set; } = string.Empty;
        public string Target { get; set; } = string.Empty;
        public bool Fuzzy { get; set; }
    }
}
