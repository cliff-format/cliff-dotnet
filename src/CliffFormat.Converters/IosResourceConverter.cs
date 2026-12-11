using System.Text;

namespace CliffFormat.Converters;

/// <summary>Converts CLIFF and Apple <c>.strings</c> resources.</summary>
public sealed class IosResourceConverter : IResourceConverter
{
    /// <inheritdoc />
    public string FormatName => "ios";

    /// <inheritdoc />
    public string FileExtension => ".strings";

    /// <inheritdoc />
    public ResourceReadResult Read(string text, ResourceReadOptions options)
    {
        Guard.NotNull(text, nameof(text));
        Guard.NotNull(options, nameof(options));
        var entries = new List<ResourceEntry>();

        for (int index = 0; index < text.Length; index++)
        {
            SkipWhitespace(text, ref index);
            if (index >= text.Length)
            {
                break;
            }

            if (text[index] == '/' && index + 1 < text.Length && text[index + 1] == '/')
            {
                while (index < text.Length && text[index] != '\n')
                {
                    index++;
                }

                continue;
            }

            if (text[index] == '/' && index + 1 < text.Length && text[index + 1] == '*')
            {
                index += 2;
                while (index + 1 < text.Length &&
                       (text[index] != '*' || text[index + 1] != '/'))
                {
                    index++;
                }

                index += 2;
                continue;
            }

            if (text[index] != '"')
            {
                throw new CliffFormatException($"Expected a quoted key at offset {index}.");
            }

            string key = ReadQuoted(text, ref index);
            SkipWhitespace(text, ref index);
            if (index >= text.Length || text[index] != '=')
            {
                throw new CliffFormatException($"Expected '=' after the key '{key}'.");
            }

            index++;
            SkipWhitespace(text, ref index);
            string value = ReadQuoted(text, ref index);
            while (index < text.Length && text[index] != ';')
            {
                index++;
            }

            if (index < text.Length)
            {
                index++;
            }

            entries.Add(options.ValueIsTarget
                ? new ResourceEntry(key, null, value)
                : new ResourceEntry(key, value, null));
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
            builder.Append('"').Append(Escape(entry.Key)).Append("\" = \"");
            builder.Append(Escape(ResourceConverterHelpers.Value(entry, options))).AppendLineLf("\";");
        }

        return builder.ToString();
    }

    private static void SkipWhitespace(string text, ref int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }
    }

    private static string ReadQuoted(string text, ref int index)
    {
        index++;
        var builder = new StringBuilder();
        while (index < text.Length && text[index] != '"')
        {
            char character = text[index++];
            if (character == '\\' && index < text.Length)
            {
                char escaped = text[index++];
                builder.Append(escaped switch
                {
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    _ => escaped
                });
            }
            else
            {
                builder.Append(character);
            }
        }

        if (index < text.Length)
        {
            index++;
        }

        return builder.ToString();
    }

    private static string Escape(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r")
            .Replace("\t", "\\t");
    }
}
