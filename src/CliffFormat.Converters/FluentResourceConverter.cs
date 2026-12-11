using System.Text;

namespace CliffFormat.Converters;

/// <summary>Converts CLIFF and Fluent <c>.ftl</c> resources.</summary>
public sealed class FluentResourceConverter : IResourceConverter
{
    /// <inheritdoc />
    public string FormatName => "fluent";

    /// <inheritdoc />
    public string FileExtension => ".ftl";

    /// <inheritdoc />
    public ResourceReadResult Read(string text, ResourceReadOptions options)
    {
        Guard.NotNull(text, nameof(text));
        Guard.NotNull(options, nameof(options));
        var entries = new List<ResourceEntry>();
        string key = string.Empty;
        string? status = null;

        foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith("# cliff-key:", StringComparison.Ordinal))
            {
                key = line.Substring("# cliff-key:".Length).Trim();
                continue;
            }

            if (line.StartsWith("# cliff-status:", StringComparison.Ordinal))
            {
                status = line.Substring("# cliff-status:".Length).Trim();
                continue;
            }

            if (line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith('.') || !line.Contains('='))
            {
                continue;
            }

            int separator = line.IndexOf('=');
            string id = line.Substring(0, separator).Trim();
            string value = Unescape(line.Substring(separator + 1).Trim());
            string entryKey = key.Length > 0 ? key : id;
            ResourceEntry entry = options.ValueIsTarget
                ? new ResourceEntry(entryKey, null, value, status)
                : new ResourceEntry(entryKey, value, null, status);
            entries.Add(entry);
            key = string.Empty;
            status = null;
        }

        return ResourceConverterHelpers.Create(options, entries);
    }

    /// <inheritdoc />
    public string Write(CliffDocument document, ResourceWriteOptions? options = null)
    {
        Guard.NotNull(document, nameof(document));
        options ??= new ResourceWriteOptions();
        var builder = new StringBuilder();
        foreach (ResourceEntry entry in ResourceConverterHelpers.Entries(document, options))
        {
            if (options.IncludeMetadata)
            {
                builder.AppendLineLf($"# cliff-key: {entry.Key}");
                if (entry.Status is not null)
                {
                    builder.AppendLineLf($"# cliff-status: {entry.Status}");
                }
            }

            builder.AppendLineLf($"{FluentId(entry.Key)} = {Escape(ResourceConverterHelpers.Value(entry, options))}");
            builder.AppendLf();
        }

        return builder.ToString();
    }

    private static string FluentId(string key)
    {
        var builder = new StringBuilder(key.Length);
        foreach (char character in key)
        {
            builder.Append(character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-'
                ? character
                : '_');
        }

        return builder.ToString();
    }

    private static string Escape(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r");
    }

    private static string Unescape(string value)
    {
        return value.Replace("\\n", "\n").Replace("\\r", "\r").Replace("\\\\", "\\");
    }
}
