using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CliffFormat.Converters;

/// <summary>Converts CLIFF and Android <c>res/values/strings.xml</c> resources.</summary>
public sealed class AndroidResourceConverter : IResourceConverter
{
    /// <inheritdoc />
    public string FormatName => "android";

    /// <inheritdoc />
    public string FileExtension => ".xml";

    /// <inheritdoc />
    public ResourceReadResult Read(string text, ResourceReadOptions options)
    {
        Guard.NotNull(text, nameof(text));
        Guard.NotNull(options, nameof(options));

        XDocument document;
        try
        {
            document = XDocument.Parse(text, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException exception)
        {
            throw new CliffFormatException($"Invalid Android resource XML: {exception.Message}", exception);
        }

        var entries = new List<ResourceEntry>();
        string? metadataKey = null;
        string? metadataStatus = null;
        foreach (XNode node in document.Root?.DescendantNodes() ?? [])
        {
            if (node is XComment comment)
            {
                string metadataText = comment.Value.Trim();
                if (metadataText.StartsWith("cliff-key:", StringComparison.Ordinal))
                {
                    metadataKey = metadataText.Substring("cliff-key:".Length).Trim();
                }
                else if (metadataText.StartsWith("cliff-status:", StringComparison.Ordinal))
                {
                    metadataStatus = metadataText.Substring("cliff-status:".Length).Trim();
                }

                continue;
            }

            if (node is not XElement element || element.Name.LocalName != "string")
            {
                continue;
            }

            string? name = metadataKey ?? (string?)element.Attribute("name");
            string? status = metadataStatus;
            metadataKey = null;
            metadataStatus = null;
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            entries.Add(options.ValueIsTarget
                ? new ResourceEntry(name!, null, element.Value, status)
                : new ResourceEntry(name!, element.Value, null, status));
        }

        return ResourceConverterHelpers.Create(options, entries);
    }

    /// <inheritdoc />
    public string Write(CliffDocument document, ResourceWriteOptions? options = null)
    {
        Guard.NotNull(document, nameof(document));
        options ??= new ResourceWriteOptions();
        var root = new XElement("resources");
        foreach (ResourceEntry entry in ResourceConverterHelpers.Entries(document, options))
        {
            if (options.IncludeMetadata)
            {
                root.Add(new XComment($" cliff-key: {entry.Key} "));
                if (entry.Status is not null)
                {
                    root.Add(new XComment($" cliff-status: {entry.Status} "));
                }
            }

            root.Add(new XElement("string",
                new XAttribute("name", AndroidName(entry.Key)),
                ResourceConverterHelpers.Value(entry, options)));
        }

        var builder = new StringBuilder();
        builder.AppendLineLf("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
        builder.AppendLineLf(root.ToString());
        return builder.ToString();
    }

    private static string AndroidName(string key)
    {
        var builder = new StringBuilder(key.Length);
        foreach (char character in key)
        {
            builder.Append(character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_'
                ? character
                : '_');
        }

        return builder.ToString();
    }
}
