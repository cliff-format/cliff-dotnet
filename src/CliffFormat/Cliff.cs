using System.Text;

namespace CliffFormat;

/// <summary>
///     Reads and validates CLIFF documents.
/// </summary>
public static class Cliff
{
    /// <summary>
    /// Checks rendered samples. Null outputs mean no target. A null sample indicates unknown output.
    /// Set covered only when the host has covered all reachable paths.
    /// </summary>
    public static (string Status, int? Cells) CheckRenderedWidth(int? limit, IEnumerable<string?>? outputs,
        bool covered = false, int? tabSize = null)
    {
        if (limit is null || outputs is null)
        {
            return ("not-applicable", null);
        }

        if (tabSize is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tabSize));
        }

        int? widest = null;
        foreach (string? output in outputs)
        {
            if (output is null || (tabSize is null && output.IndexOf('\t') >= 0))
            {
                covered = false;
                continue;
            }
            foreach (string line in output.Split('\r', '\n'))
            {
                int cells = 0;
                bool first = true;
                foreach (string part in line.Split('\t'))
                {
                    if (!first && tabSize is int size)
                    {
                        cells += size - cells % size;
                    }

                    cells += CliffDisplayWidth.Cells(part);
                    first = false;
                }
                widest = Math.Max(widest ?? 0, cells);
            }
        }
        return (widest > limit ? "fail" : covered && widest.HasValue ? "pass" : "incomplete", widest);
    }

    /// <summary>
    ///     Parses CLIFF text in the mode selected by the options.
    /// </summary>
    /// <param name="text">
    ///     The CLIFF source text.
    /// </param>
    /// <param name="options">
    ///     The parser limits and mode.
    /// </param>
    /// <returns>
    ///     The parsed document.
    /// </returns>
    /// <exception cref="CliffFormatException">
    ///     The text is not CLIFF in the requested mode.
    /// </exception>
    public static CliffDocument Parse(string text, CliffParseOptions? options = null)
    {
        Guard.NotNull(text, nameof(text));
        CliffParseOptions parseOptions = options ?? new CliffParseOptions();
        CliffDocument document = CliffParser.Parse(text, parseOptions);
        if (parseOptions.Tolerant)
        {
            EnsureTolerantDocumentIsValid(document);
        }

        return document;
    }

    /// <summary>
    ///     Parses strict or tolerant CLIFF text, according to the options.
    /// </summary>
    /// <param name="text">
    ///     The CLIFF source text.
    /// </param>
    /// <param name="options">
    ///     The parser limits and mode.
    /// </param>
    /// <returns>
    ///     The parsed document; tolerant mode records repairs in
    ///     <see cref="CliffDocument.Repairs" />.
    /// </returns>
    /// <exception cref="CliffFormatException">
    ///     The text is not CLIFF in the requested mode.
    /// </exception>
    public static CliffDocument ParseTolerant(
        string text,
        CliffParseOptions? options = null)
    {
        return Parse(
            text,
            (options ?? new CliffParseOptions()) with { Tolerant = true });
    }

    private static void EnsureTolerantDocumentIsValid(CliffDocument document)
    {
        List<CliffDiagnostic> diagnostics = CliffValidator.Validate(
            document,
            new CliffValidateOptions { CheckWidth = false });
        CliffDiagnostic? error = diagnostics.FirstOrDefault(diagnostic =>
            diagnostic.Severity == CliffSeverity.Error);
        if (error is not null)
        {
            throw new CliffFormatException(
                error.Message,
                error.Line ?? 1,
                document.SourceText,
                error.Column,
                error.Code)
            {
                Diagnostics = diagnostics.AsReadOnly(),
                Repairs = document.Repairs
            };
        }
    }

    /// <summary>
    ///     Reads and parses a UTF-8 CLIFF file.
    /// </summary>
    /// <param name="path">
    ///     The path of the file to read.
    /// </param>
    /// <param name="options">
    ///     The parser limits and mode.
    /// </param>
    /// <returns>
    ///     The parsed document, with <see cref="CliffDocument.Path" /> set to the file path.
    /// </returns>
    /// <exception cref="CliffFormatException">
    ///     The file cannot be read or is not CLIFF in the requested mode.
    /// </exception>
    public static CliffDocument Load(string path, CliffParseOptions? options = null)
    {
        Guard.NotNullOrWhiteSpace(path, nameof(path));

        if (options?.MaxDocumentBytes > 0)
        {
            long length = -1;
            try
            {
                length = new FileInfo(path).Length;
            }
            catch (Exception exception) when (
                exception is IOException or
                    UnauthorizedAccessException or
                    ArgumentException or
                    NotSupportedException)
            {
            }

            if (length > options.MaxDocumentBytes)
            {
                throw new CliffFormatException(
                    $"The file is {length} bytes, exceeding the {options.MaxDocumentBytes} byte limit.",
                    1,
                    code: CliffDiagnosticCodes.LimitExceeded);
            }
        }

        string text;
        try
        {
            text = new UTF8Encoding(false, true).GetString(File.ReadAllBytes(path));
        }
        catch (DecoderFallbackException exception)
        {
            throw new CliffFormatException($"The file is not valid UTF-8: {exception.Message}", exception);
        }
        catch (IOException exception)
        {
            throw new CliffFormatException($"The file cannot be read: {exception.Message}", exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new CliffFormatException($"The file cannot be read: {exception.Message}", exception);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new CliffFormatException(
                $"The file path '{path}' is not valid: {exception.Message}",
                exception);
        }

        CliffDocument document = Parse(text, options);
        document.Path = path;
        return document;
    }

    /// <summary>
    ///     Reads and parses several CLIFF files in the given order.
    /// </summary>
    /// <param name="paths">The file paths.</param>
    /// <param name="options">The parser limits and mode.</param>
    /// <returns>The parsed documents, in the same order as the paths.</returns>
    /// <exception cref="CliffFormatException">A file cannot be read or is not CLIFF.</exception>
    public static IReadOnlyList<CliffDocument> LoadAll(
        IEnumerable<string> paths,
        CliffParseOptions? options = null)
    {
        Guard.NotNull(paths, nameof(paths));
        var documents = new List<CliffDocument>();
        foreach (string path in paths)
        {
            documents.Add(Load(path, options));
        }

        return documents.AsReadOnly();
    }

    /// <summary>
    ///     Reads and parses every matching CLIFF file under a directory, ordered
    ///     by ordinal path so a translation set is deterministic.
    /// </summary>
    /// <param name="directory">The root directory.</param>
    /// <param name="searchPattern">The file pattern. The default is <c>*.cliff</c>.</param>
    /// <param name="searchOption">Whether to search subdirectories.</param>
    /// <param name="options">The parser limits and mode.</param>
    /// <returns>The parsed documents, ordered by path.</returns>
    /// <exception cref="CliffFormatException">A file cannot be read or is not CLIFF.</exception>
    public static IReadOnlyList<CliffDocument> LoadDirectory(
        string directory,
        string searchPattern = "*.cliff",
        SearchOption searchOption = SearchOption.AllDirectories,
        CliffParseOptions? options = null)
    {
        Guard.NotNullOrWhiteSpace(directory, nameof(directory));
        Guard.NotNullOrWhiteSpace(searchPattern, nameof(searchPattern));
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"The CLIFF directory '{directory}' does not exist.");
        }

        string[] paths = Directory
            .EnumerateFiles(directory, searchPattern, searchOption)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
        return LoadAll(paths, options);
    }

    /// <summary>
    ///     Writes a document in canonical CLIFF form.
    /// </summary>
    /// <param name="document">
    ///     The document to serialize.
    /// </param>
    /// <param name="options">
    ///     The version-preservation setting.
    /// </param>
    /// <returns>
    ///     Canonical CLIFF text with LF line endings.
    /// </returns>
    public static string Serialize(
        CliffDocument document,
        CliffSerializeOptions? options = null)
    {
        Guard.NotNull(document, nameof(document));
        return CliffSerializer.Serialize(document, options ?? new CliffSerializeOptions());
    }

    /// <summary>
    ///     Validates an already parsed document.
    /// </summary>
    /// <param name="document">
    ///     The document to validate.
    /// </param>
    /// <param name="options">
    ///     The optional width, layout and style checks.
    /// </param>
    /// <returns>
    ///     The diagnostics in document order.
    /// </returns>
    public static IReadOnlyList<CliffDiagnostic> Validate(
        CliffDocument document,
        CliffValidateOptions? options = null)
    {
        Guard.NotNull(document, nameof(document));
        return CliffValidator.Validate(document, options ?? new CliffValidateOptions()).AsReadOnly();
    }

    /// <summary>
    ///     Validates several documents and reports canonical IDs that collide
    ///     across files.
    /// </summary>
    /// <param name="documents">
    ///     The documents that form one translation project.
    /// </param>
    /// <param name="options">
    ///     The optional width, layout and style checks.
    /// </param>
    /// <returns>
    ///     The combined diagnostics.
    /// </returns>
    public static IReadOnlyList<CliffDiagnostic> ValidateProject(
        IEnumerable<CliffDocument> documents,
        CliffValidateOptions? options = null)
    {
        Guard.NotNull(documents, nameof(documents));
        return CliffValidator.ValidateProject(documents, options ?? new CliffValidateOptions()).AsReadOnly();
    }

    /// <summary>
    ///     Validates several documents and reports translation-set mismatches:
    ///     missing keys, inconsistent sources, duplicate target languages and
    ///     placeholder differences.
    /// </summary>
    /// <param name="documents">
    ///     The documents that form one translation set.
    /// </param>
    /// <param name="options">
    ///     The optional width, layout and style checks.
    /// </param>
    /// <returns>
    ///     The combined diagnostics.
    /// </returns>
    public static IReadOnlyList<CliffDiagnostic> ValidateTranslationSet(
        IEnumerable<CliffDocument> documents,
        CliffValidateOptions? options = null)
    {
        Guard.NotNull(documents, nameof(documents));

        var list = documents.ToList();
        CliffValidateOptions validateOptions = options ?? new CliffValidateOptions();
        var diagnostics = new List<CliffDiagnostic>();
        foreach (CliffDocument document in list)
        {
            diagnostics.AddRange(Validate(document, validateOptions));
        }

        diagnostics.AddRange(CliffTranslationSet.Create(list).Diagnostics);
        return diagnostics.AsReadOnly();
    }

    /// <summary>
    ///     Parses and validates strict CLIFF text.
    /// </summary>
    /// <param name="text">
    ///     The CLIFF source text.
    /// </param>
    /// <param name="options">
    ///     The optional layout and style checks.
    /// </param>
    /// <returns>
    ///     The diagnostics in document order.
    /// </returns>
    /// <exception cref="CliffFormatException">
    ///     The text is not strict CLIFF.
    /// </exception>
    public static IReadOnlyList<CliffDiagnostic> Validate(
        string text,
        CliffValidateOptions? options = null)
    {
        Guard.NotNull(text, nameof(text));
        return Validate(Parse(text), options);
    }
}
