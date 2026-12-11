using CliffFormat.Converters;
using Microsoft.Build.Framework;
using Task = Microsoft.Build.Utilities.Task;

namespace CliffFormat.MSBuild;

/// <summary>
///     Generates RESX files from CLIFF documents during an MSBuild build.
/// </summary>
public sealed class GenerateCliffResx : Task
{
    /// <summary>
    ///     Gets or sets the CLIFF source files.
    /// </summary>
    [Required]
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

    /// <inheritdoc />
    public override bool Execute()
    {
        if (!TryParseKeyStyle(KeyStyle, out ResxKeyStyle keyStyle))
        {
            Log.LogError($"CliffFormat: unknown key style '{KeyStyle}'.");
            return false;
        }

        string outputDirectory = Path.GetFullPath(OutputDirectory);

        foreach (ITaskItem source in Sources)
        {
            string path = Path.GetFullPath(source.ItemSpec);
            try
            {
                CliffDocument document = Cliff.Load(path);
                IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(document);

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

                if (diagnostics.Any(diagnostic => diagnostic.Severity == CliffSeverity.Error))
                {
                    continue;
                }

                string baseName = source.GetMetadata("BaseName");
                ResxExportResult result = ResxExporter.ExportToDirectory(
                    document,
                    outputDirectory,
                    new ResxExportOptions
                    {
                        BaseName = string.IsNullOrWhiteSpace(baseName) ? null : baseName,
                        KeyStyle = keyStyle,
                        IncludeComments = IncludeComments,
                        Validate = false
                    });

                foreach (ResxFile file in result.Files)
                {
                    Log.LogMessage(
                        MessageImportance.Normal,
                        $"CliffFormat: wrote {Path.Combine(outputDirectory, file.FileName)}");
                }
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

        return !Log.HasLoggedErrors;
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
}
