using System.Text;

namespace CliffFormat.Converters;

/// <summary>Converts CLIFF and a UTF-8 CSV table with key/source/target columns.</summary>
public sealed class CsvResourceConverter : IResourceConverter
{
    private static readonly string[] Columns = ["key", "source", "target", "status", "type", "context"];

    /// <inheritdoc />
    public string FormatName => "csv";

    /// <inheritdoc />
    public string FileExtension => ".csv";

    /// <inheritdoc />
    public ResourceReadResult Read(string text, ResourceReadOptions options)
    {
        Guard.NotNull(text, nameof(text));
        Guard.NotNull(options, nameof(options));

        List<List<string>> rows = ParseRows(text);
        if (rows.Count == 0)
        {
            return ResourceConverterHelpers.Create(options, Array.Empty<ResourceEntry>());
        }

        var header = rows[0].Select(value => value.Trim().ToLowerInvariant()).ToList();
        bool hasHeader = header.Contains("key") || header.Contains("source") || header.Contains("target");
        int start = hasHeader ? 1 : 0;

        int Index(string name)
        {
            return header.IndexOf(name);
        }

        int keyIndex = hasHeader ? Math.Max(0, Index("key")) : 0;
        int sourceIndex = Index("source");
        int targetIndex = Index("target");
        int statusIndex = Index("status");
        int typeIndex = Index("type");
        int contextIndex = Index("context");
        int valueIndex = hasHeader ? Math.Max(sourceIndex, targetIndex) : 1;

        var entries = new List<ResourceEntry>();
        for (int rowIndex = start; rowIndex < rows.Count; rowIndex++)
        {
            List<string> row = rows[rowIndex];
            if (row.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            string Cell(int index)
            {
                return index >= 0 && index < row.Count ? row[index] : string.Empty;
            }

            string key = Cell(keyIndex);
            if (key.Length == 0)
            {
                continue;
            }

            string? source = sourceIndex >= 0 ? Cell(sourceIndex) : null;
            string? target = targetIndex >= 0 ? Cell(targetIndex) : null;
            if (source is null && target is null)
            {
                string value = Cell(valueIndex);
                if (options.ValueIsTarget)
                {
                    target = value;
                }
                else
                {
                    source = value;
                }
            }

            entries.Add(new ResourceEntry(
                key,
                source,
                target,
                NullIfEmpty(Cell(statusIndex)),
                NullIfEmpty(Cell(typeIndex)),
                NullIfEmpty(Cell(contextIndex))));
        }

        return ResourceConverterHelpers.Create(options, entries);
    }

    /// <inheritdoc />
    public string Write(CliffDocument document, ResourceWriteOptions? options = null)
    {
        Guard.NotNull(document, nameof(document));
        options ??= new ResourceWriteOptions();
        var builder = new StringBuilder();
        builder.AppendLineLf(string.Join(",", Columns));
        foreach (ResourceEntry entry in ResourceConverterHelpers.Entries(document, options))
        {
            builder.AppendLineLf(string.Join(",",
                Quote(entry.Key),
                Quote(entry.Source ?? string.Empty),
                Quote(entry.Target ?? string.Empty),
                Quote(entry.Status ?? string.Empty),
                Quote(entry.Type ?? string.Empty),
                Quote(entry.Context ?? string.Empty)));
        }

        return builder.ToString();
    }

    private static string? NullIfEmpty(string value)
    {
        return value.Length == 0 ? null : value;
    }

    private static string Quote(string value)
    {
        return $"\"{value.Replace("\"", "\"\"")}\"";
    }

    private static List<List<string>> ParseRows(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var value = new StringBuilder();
        bool quoted = false;

        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (quoted)
            {
                if (character == '"')
                {
                    if (index + 1 < text.Length && text[index + 1] == '"')
                    {
                        value.Append('"');
                        index++;
                    }
                    else
                    {
                        quoted = false;
                    }

                    continue;
                }

                value.Append(character);
                continue;
            }

            switch (character)
            {
                case '"':
                    quoted = true;
                    break;
                case ',':
                    row.Add(value.ToString());
                    value.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    row.Add(value.ToString());
                    value.Clear();
                    rows.Add(row);
                    row = new List<string>();
                    break;
                default:
                    value.Append(character);
                    break;
            }
        }

        row.Add(value.ToString());
        if (row.Count > 1 || row[0].Length > 0)
        {
            rows.Add(row);
        }

        return rows;
    }
}
