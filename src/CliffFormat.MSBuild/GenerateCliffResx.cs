using System.Diagnostics.CodeAnalysis;
using CliffFormat.Converters;
using Microsoft.Build.Framework;
using Task = Microsoft.Build.Utilities.Task;

namespace CliffFormat.MSBuild;

/// <summary>
///     Generates RESX files from CLIFF documents during an MSBuild build.
/// </summary>
/// <remarks>
///     All documents that share a RESX base name form one translation set. The task
///     writes the neutral RESX from the source-language document and one target RESX
///     from each other document. This keeps the neutral file independent of item
///     order and reports cross-language errors before any file is written.
/// </remarks>
public sealed class GenerateCliffResx : Task
{
    /// <summary>
    ///     Gets or sets the CLIFF source files.
    /// </summary>
    [Required]
    [SuppressMessage(
        "Performance",
        "CA1819:Properties should not return arrays",
        Justification = "MSBuild binds task parameters as arrays.")]
    public ITaskItem[] Sources { get; set; } = [];

    /// <summary>
    ///     Gets or sets the directory that receives the generated RESX files.
    /// </summary>
    [Required]
    public string OutputDirectory { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the key style: <c>canonical</c> or <c>entry</c>.
    /// </summary>
    public string KeyStyle { get; set; } = "canonical";

    /// <summary>
    ///     Gets or sets whether metadata comments are written.
    /// </summary>
    public bool IncludeComments { get; set; } = true;

    /// <summary>
    ///     Gets or sets whether RESX files in the output directory that this build did
    ///     not generate are removed. The default is <see langword="false" /> because
    ///     an output directory may also hold hand-written resources.
    /// </summary>
    public bool RemoveStaleFiles { get; set; }

    /// <inheritdoc />
    public override bool Execute()
    {
        if (!TryParseKeyStyle(KeyStyle, out ResxKeyStyle keyStyle))
        {
            Log.LogError($"CliffFormat: unknown key style '{KeyStyle}'.");
            return false;
        }

        string outputDirectory = Path.GetFullPath(OutputDirectory);
        var resources = new List<ResourceItem>();
        foreach (ITaskItem source in Sources)
        {
            string path = Path.GetFullPath(source.ItemSpec);
            try
            {
                CliffDocument document = Cliff.Load(path);
                IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(document);
                ReportDiagnostics(path, diagnostics);
                if (diagnostics.Any(diagnostic => diagnostic.Severity == CliffSeverity.Error))
                {
                    continue;
                }

                string baseName = source.GetMetadata("BaseName");
                if (string.IsNullOrWhiteSpace(baseName))
                {
                    baseName = document.Header.Clan;
                }

                if (string.IsNullOrWhiteSpace(baseName))
                {
                    Log.LogError(
                        $"CliffFormat: '{path}' has no RESX base name. Set the BaseName metadata or the clan header.");
                    continue;
                }

                resources.Add(new ResourceItem(baseName, document));
            }
            catch (CliffFormatException exception)
            {
                Log.LogError(
                    null,
                    exception.Code,
                    null,
                    path,
                    exception.Line ?? 0,
                    0,
                    0,
                    0,
                    $"CliffFormat: {exception.Message}");
            }
            catch (Exception exception) when (
                exception is IOException or
                    UnauthorizedAccessException or
                    InvalidOperationException or
                    ArgumentException)
            {
                Log.LogError(
                    null,
                    null,
                    null,
                    path,
                    0,
                    0,
                    0,
                    0,
                    $"CliffFormat: {exception.Message}");
            }
        }

        if (Log.HasLoggedErrors)
        {
            return false;
        }

        if (resources.Count == 0)
        {
            // No sources means no ownership of the output directory; never prune it.
            return true;
        }

        var generated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (IGrouping<string, ResourceItem> group in resources.GroupBy(
                     item => item.BaseName,
                     StringComparer.OrdinalIgnoreCase))
        {
            WriteGroup(group.Key, group.Select(item => item.Document).ToList(), outputDirectory, keyStyle, generated);
        }

        if (Log.HasLoggedErrors)
        {
            return false;
        }

        if (RemoveStaleFiles)
        {
            RemoveStaleFilesFrom(outputDirectory, generated);
        }

        return true;
    }

    private void WriteGroup(
        string baseName,
        List<CliffDocument> documents,
        string outputDirectory,
        ResxKeyStyle keyStyle,
        HashSet<string> generated)
    {
        if (documents.Select(document => document.Header.Namespace).Distinct(StringComparer.Ordinal).Count() > 1 ||
            documents.Select(document => document.Header.Clan).Distinct(StringComparer.Ordinal).Count() > 1)
        {
            Log.LogError(
                $"CliffFormat: RESX base name '{baseName}' is used by documents with different namespaces or clans.");
            return;
        }

        if (documents.Select(document => document.Header.SourceLanguage)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() > 1)
        {
            Log.LogError(
                $"CliffFormat: RESX base name '{baseName}' is used by documents with different source languages.");
            return;
        }

        if (documents.Select(document => document.Header.VariantTag).Distinct(StringComparer.Ordinal).Count() > 1)
        {
            Log.LogError(
                $"CliffFormat: RESX base name '{baseName}' mixes standard and glossary documents.");
            return;
        }

        var set = CliffTranslationSet.Create(documents);
        foreach (CliffDiagnostic diagnostic in set.Diagnostics)
        {
            if (diagnostic.Severity == CliffSeverity.Error)
            {
                Log.LogError($"CliffFormat: {diagnostic}");
            }
            else if (diagnostic.Severity == CliffSeverity.Warning)
            {
                Log.LogWarning($"CliffFormat: {diagnostic}");
            }
        }

        if (set.Diagnostics.Any(diagnostic => diagnostic.Severity == CliffSeverity.Error))
        {
            return;
        }

        var sourceDocuments = documents
            .Where(document => string.Equals(
                document.Header.TargetLanguage,
                document.Header.SourceLanguage,
                StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (sourceDocuments.Count > 1)
        {
            Log.LogError(
                $"CliffFormat: RESX base name '{baseName}' has {sourceDocuments.Count} source-language documents.");
            return;
        }

        bool hasSourceDocument = sourceDocuments.Count == 1;
        CliffDocument sourceDocument;
        if (hasSourceDocument)
        {
            sourceDocument = sourceDocuments[0];
        }
        else
        {
            // A single target-language document is a valid CLIFF input for both RESX
            // files, and a set without a source document still has equal source text
            // when CliffTranslationSet reports no errors.
            sourceDocument = documents[0];
            Log.LogMessage(
                MessageImportance.High,
                $"CliffFormat: '{baseName}' has no source-language document; using '{sourceDocument.Path}' for the neutral file.");
        }

        WriteDocument(baseName, sourceDocument, ResxExportRole.Neutral, outputDirectory, keyStyle, generated);
        foreach (CliffDocument document in documents)
        {
            // When a source-language document exists it has no target file. A set
            // without one still needs a target file for the document that supplied
            // the neutral source text.
            if (hasSourceDocument && ReferenceEquals(document, sourceDocument))
            {
                continue;
            }

            WriteDocument(baseName, document, ResxExportRole.Target, outputDirectory, keyStyle, generated);
        }
    }

    private void WriteDocument(
        string baseName,
        CliffDocument document,
        ResxExportRole role,
        string outputDirectory,
        ResxKeyStyle keyStyle,
        HashSet<string> generated)
    {
        try
        {
            ResxExportResult result = ResxExporter.ExportToDirectory(
                document,
                outputDirectory,
                new ResxExportOptions
                {
                    BaseName = baseName,
                    KeyStyle = keyStyle,
                    IncludeComments = IncludeComments,
                    Validate = false,
                    Role = role
                });

            foreach (ResxFile file in result.Files)
            {
                string path = Path.Combine(outputDirectory, file.FileName);
                generated.Add(path);
                Log.LogMessage(MessageImportance.Normal, $"CliffFormat: wrote {path}");
            }
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                InvalidOperationException or
                ArgumentException)
        {
            Log.LogError($"CliffFormat: {exception.Message}");
        }
    }

    private void RemoveStaleFilesFrom(string outputDirectory, HashSet<string> generated)
    {
        if (!Directory.Exists(outputDirectory))
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(outputDirectory, "*.resx", SearchOption.TopDirectoryOnly))
        {
            if (generated.Contains(path))
            {
                continue;
            }

            try
            {
                File.Delete(path);
                Log.LogMessage(MessageImportance.Normal, $"CliffFormat: removed stale {path}");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Log.LogWarning($"CliffFormat: could not remove stale '{path}': {exception.Message}");
            }
        }
    }

    private void ReportDiagnostics(string path, IReadOnlyList<CliffDiagnostic> diagnostics)
    {
        foreach (CliffDiagnostic diagnostic in diagnostics)
        {
            if (diagnostic.Severity == CliffSeverity.Error)
            {
                Log.LogError(
                    null,
                    diagnostic.Code,
                    null,
                    path,
                    diagnostic.Line ?? 0,
                    0,
                    0,
                    0,
                    diagnostic.Message);
            }
            else if (diagnostic.Severity == CliffSeverity.Warning)
            {
                Log.LogWarning(
                    null,
                    diagnostic.Code,
                    null,
                    path,
                    diagnostic.Line ?? 0,
                    0,
                    0,
                    0,
                    diagnostic.Message);
            }
        }
    }

    private static bool TryParseKeyStyle(string value, out ResxKeyStyle style)
    {
        switch (value.Trim().ToLowerInvariant())
        {
            case "canonical":
            case "canonical-id":
                style = ResxKeyStyle.CanonicalId;
                return true;
            case "entry":
            case "entry-id":
                style = ResxKeyStyle.EntryId;
                return true;
            default:
                style = ResxKeyStyle.CanonicalId;
                return false;
        }
    }

    private sealed class ResourceItem
    {
        public ResourceItem(string baseName, CliffDocument document)
        {
            BaseName = baseName;
            Document = document;
        }

        public string BaseName { get; }

        public CliffDocument Document { get; }
    }
}
