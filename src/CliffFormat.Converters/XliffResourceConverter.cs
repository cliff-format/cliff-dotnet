using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CliffFormat.Converters;

/// <summary>Converts CLIFF and XLIFF 2.0/1.2 units.</summary>
public sealed class XliffResourceConverter : IResourceConverter
{
    private static readonly XNamespace Xliff2 = "urn:oasis:names:tc:xliff:document:2.0";
    private static readonly XNamespace Xliff12 = "urn:oasis:names:tc:xliff:document:1.2";

    /// <inheritdoc />
    public string FormatName => "xliff";

    /// <inheritdoc />
    public string FileExtension => ".xlf";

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
            throw new CliffFormatException($"Invalid XLIFF XML: {exception.Message}", exception);
        }

        var entries = new List<ResourceEntry>();
        foreach (XElement element in document.Descendants().Where(element =>
                     element.Name.LocalName is "unit" or "trans-unit"))
        {
            string? key = (string?)element.Attribute("id") ?? (string?)element.Attribute("resname");
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            string? source = element.Descendants().FirstOrDefault(child =>
                child.Name.LocalName == "source")?.Value;
            string? target = element.Descendants().FirstOrDefault(child =>
                child.Name.LocalName == "target")?.Value;
            string? state = (string?)element.Attribute("state")
                            ?? (string?)element.Descendants()
                                .FirstOrDefault(child => child.Name.LocalName is "segment" or "target")
                                ?.Attribute("state");
            entries.Add(new ResourceEntry(key!, source, target, state));
        }

        return ResourceConverterHelpers.Create(options, entries);
    }

    /// <inheritdoc />
    public string Write(CliffDocument document, ResourceWriteOptions? options = null)
    {
        Guard.NotNull(document, nameof(document));
        options ??= new ResourceWriteOptions();
        var xliff = new XElement(Xliff2 + "xliff",
            new XAttribute("version", "2.0"),
            new XAttribute("srcLang", document.Header.SourceLanguage),
            new XAttribute("trgLang", document.Header.TargetLanguage));
        var file = new XElement(Xliff2 + "file",
            new XAttribute("id", "f1"),
            new XAttribute("original", document.Header.Clan));
        foreach (ResourceEntry entry in ResourceConverterHelpers.Entries(document, options))
        {
            var unit = new XElement(Xliff2 + "unit", new XAttribute("id", entry.Key));
            var segment = new XElement(Xliff2 + "segment");
            if (entry.Status is not null)
            {
                segment.Add(new XAttribute("state", entry.Status));
            }

            segment.Add(new XElement(Xliff2 + "source", entry.Source ?? string.Empty));
            if (entry.Target is not null)
            {
                segment.Add(new XElement(Xliff2 + "target", entry.Target));
            }

            unit.Add(segment);
            file.Add(unit);
        }

        xliff.Add(file);
        var builder = new StringBuilder();
        builder.AppendLineLf("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
        builder.AppendLineLf(xliff.ToString());
        return builder.ToString();
    }
}
