using System.Collections.ObjectModel;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CliffFormat.Converters;

/// <summary>
///     Exports a CLIFF document as neutral and target-culture RESX files.
/// </summary>
public static class ResxExporter
{
    private const string ResourceMimeType = "text/microsoft-resx";

    private const string Reader =
        "System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089";

    private const string Writer =
        "System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089";

    /// <summary>
    ///     Exports the document as one neutral RESX and, when the target language differs,
    ///     one target-culture RESX. <see cref="ResxExportOptions.Role" /> selects a
    ///     single side, which a multi-document build uses to write each culture once.
    /// </summary>
    /// <param name="document">
    ///     The document to export.
    /// </param>
    /// <param name="options">
    ///     The resource name, key style and comment settings.
    /// </param>
    /// <returns>
    ///     The generated files and validation diagnostics.
    /// </returns>
    public static ResxExportResult Export(
        CliffDocument document,
        ResxExportOptions? options = null)
    {
        Guard.NotNull(document, nameof(document));
        options ??= new ResxExportOptions();

        CliffDiagnostic[] diagnostics = options.Validate
            ? Cliff.Validate(document).ToArray()
            : Array.Empty<CliffDiagnostic>();

        string? baseName = string.IsNullOrWhiteSpace(options.BaseName)
            ? document.Header.Clan
            : options.BaseName;

        if (string.IsNullOrWhiteSpace(baseName))
        {
            throw new InvalidOperationException("The RESX base name is empty.");
        }

        if (baseName!.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            baseName.Contains('/') ||
            baseName.Contains('\\'))
        {
            throw new ArgumentException($"The RESX base name '{baseName}' is not a file name.", nameof(options));
        }

        string sourceCulture = document.Header.SourceLanguage;
        string targetCulture = document.Header.TargetLanguage;
        var files = new List<ResxFile>();
        if (options.Role is ResxExportRole.Both or ResxExportRole.Neutral)
        {
            files.Add(CreateFile(document, baseName + ".resx", sourceCulture, true, options));
        }

        if (options.Role is ResxExportRole.Both or ResxExportRole.Target &&
            !string.IsNullOrWhiteSpace(targetCulture) &&
            !string.Equals(targetCulture, sourceCulture, StringComparison.OrdinalIgnoreCase))
        {
            files.Add(CreateFile(
                document,
                $"{baseName}.{targetCulture}.resx",
                targetCulture,
                false,
                options));
        }

        return new ResxExportResult(files, diagnostics);
    }

    /// <summary>
    ///     Exports the document and writes each RESX file to a directory.
    /// </summary>
    /// <param name="document">
    ///     The document to export.
    /// </param>
    /// <param name="directory">
    ///     The destination directory.
    /// </param>
    /// <param name="options">
    ///     The resource name, key style and comment settings.
    /// </param>
    /// <returns>
    ///     The generated files and validation diagnostics.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    ///     Validation reported errors, so no file was written.
    /// </exception>
    public static ResxExportResult ExportToDirectory(
        CliffDocument document,
        string directory,
        ResxExportOptions? options = null)
    {
        Guard.NotNullOrWhiteSpace(directory, nameof(directory));

        ResxExportResult result = Export(document, options);
        if (result.HasErrors)
        {
            throw new InvalidOperationException(
                "The document has validation errors, so RESX files were not written.");
        }

        Directory.CreateDirectory(directory);
        foreach (ResxFile file in result.Files)
        {
            string path = Path.Combine(directory, file.FileName);
            if (File.Exists(path) &&
                string.Equals(File.ReadAllText(path), file.Content, StringComparison.Ordinal))
            {
                continue;
            }

            File.WriteAllText(path, file.Content, new UTF8Encoding(false));
        }

        return result;
    }

    private static ResxFile CreateFile(
        CliffDocument document,
        string fileName,
        string culture,
        bool neutral,
        ResxExportOptions options)
    {
        var root = new XElement("root",
            new XElement("resheader",
                new XAttribute("name", "resmimetype"),
                new XElement("value", ResourceMimeType)),
            new XElement("resheader",
                new XAttribute("name", "version"),
                new XElement("value", "2.0")),
            new XElement("resheader",
                new XAttribute("name", "reader"),
                new XElement("value", Reader)),
            new XElement("resheader",
                new XAttribute("name", "writer"),
                new XElement("value", Writer)));

        var seenKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (CliffGroup group in document.Groups)
        {
            foreach (CliffEntry entry in group.Entries)
            {
                string? value = neutral ? entry.Source : entry.Target;
                if (!neutral && string.IsNullOrEmpty(value))
                {
                    continue;
                }

                string key = GetKey(document, group, entry, options.KeyStyle);
                if (!seenKeys.Add(key))
                {
                    throw new InvalidOperationException(
                        $"The RESX key '{key}' is produced more than once. Use the canonical key style or rename the entries.");
                }

                var data = new XElement("data",
                    new XAttribute("name", key),
                    new XAttribute(XNamespace.Xml + "space", "preserve"),
                    new XElement("value", value ?? string.Empty));

                if (options.IncludeComments)
                {
                    string comment = BuildComment(group, entry, neutral);
                    if (comment.Length > 0)
                    {
                        data.Add(new XElement("comment", comment));
                    }
                }

                root.Add(data);
            }
        }

        var xml = new XDocument(new XDeclaration("1.0", "utf-8", null), root);
        return new ResxFile(culture, fileName, Serialize(xml), neutral);
    }

    private static string GetKey(
        CliffDocument document,
        CliffGroup group,
        CliffEntry entry,
        ResxKeyStyle style)
    {
        return style == ResxKeyStyle.EntryId
            ? entry.Id
            : $"{document.Header.Namespace}.{document.Header.Clan}.{group.Path}.{entry.Id}";
    }

    private static string BuildComment(CliffGroup group, CliffEntry entry, bool neutral)
    {
        var parts = new List<string>();
        if (!neutral && !string.IsNullOrEmpty(entry.Source))
        {
            parts.Add($"source: {ResxMetadataComment.Escape(entry.Source)}");
        }

        string? type = entry.Type ?? group.Type;
        if (!string.IsNullOrEmpty(type))
        {
            parts.Add($"type: {ResxMetadataComment.Escape(type)}");
        }

        Collection<string> emotions = entry.Emotions.Count > 0 ? entry.Emotions : group.Emotions;
        if (emotions.Count > 0)
        {
            parts.Add($"emotion: [{string.Join(", ", emotions)}]");
        }

        if (!string.IsNullOrEmpty(entry.Status))
        {
            parts.Add($"status: {ResxMetadataComment.Escape(entry.Status)}");
        }

        string context = JoinContext(group.Context, entry.Context);
        if (!string.IsNullOrEmpty(context))
        {
            parts.Add($"context: {ResxMetadataComment.Escape(context)}");
        }

        int? maxWidth = entry.MaxWidth ?? group.MaxWidth;
        if (maxWidth is not null)
        {
            parts.Add($"max-width: {maxWidth.Value}");
        }

        if (entry.References.Count > 0)
        {
            parts.Add(
                $"reference: {ResxMetadataComment.Escape($"[{string.Join(", ", entry.References.Select(CliffString.Quote))}]")}");
        }

        if (!string.IsNullOrEmpty(entry.Reviewer))
        {
            parts.Add($"reviewer: {ResxMetadataComment.Escape(entry.Reviewer)}");
        }

        return string.Join("; ", parts)
            .Replace('\r', ' ')
            .Replace('\n', ' ');
    }

    private static string JoinContext(string? groupContext, string? entryContext)
    {
        if (string.IsNullOrEmpty(groupContext))
        {
            return entryContext ?? string.Empty;
        }

        return string.IsNullOrEmpty(entryContext)
            ? groupContext!
            : $"{groupContext} {entryContext}";
    }

    private static string Serialize(XDocument document)
    {
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false),
            Indent = true,
            IndentChars = "  ",
            NewLineChars = "\n",
            NewLineHandling = NewLineHandling.Replace,
            OmitXmlDeclaration = false
        };

        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, settings))
        {
            document.Save(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
