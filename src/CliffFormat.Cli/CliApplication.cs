using System.Reflection;
using System.Text;
using CliffFormat.Converters;
using CliffFormat.Generators;

namespace CliffFormat.Cli;

internal static class CliApplication
{
    internal const string Usage = """
                                  Usage: cliff-format <command> [options]

                                  Commands:
                                    validate <file>... [options]   Validate one or more CLIFF documents
                                    generate <file>... [options]   Generate a C# or JSON catalog
                                    export <file> [--tolerant]     Export a CLIFF document to another resource format
                                    import <file>                  Import RESX files into a CLIFF document
                                    sync <path>...                 Generate and merge CLIFF files from C# declarations
                                    --help                         Show this help
                                    --version                      Show the tool version

                                  Common options:
                                    --tolerant             Apply Appendix C repairs and report each one

                                  Validate options:
                                    --style                Report style-guide deviations as warnings
                                    --check-layout         Promote layout mismatches from warnings to errors
                                    --check-width          Report display width overflow as warnings
                                    --no-check-width       Disable the width check (the default)

                                  Generate options:
                                    --generator <name>     csharp (default) or json
                                    --output <file>        Output file; default is the generator file name
                                    --namespace <name>     C# namespace; default CliffFormat.Generated
                                    --class-name <name>    C# class name; default CliffCatalog

                                  Export options:
                                    --format <name>        resx (default), json, yaml, csv, po, xliff, fluent, android, ios
                                    --output <path>        Destination directory for resx, or output file/directory for other formats
                                    --base-name <name>     Resource base name; default is the document clan
                                    --key-style <style>    canonical (default) or entry
                                    --no-comments          Omit metadata comments where the format supports them

                                  Import options:
                                    --format <name>            resx (default), json, yaml, csv, po, xliff, fluent, android, ios
                                    --target <file>            Target-culture RESX file (resx only)
                                    --output <file>            Destination CLIFF file (required)
                                    --target-language <tag>    Target language; inferred from the target file name
                                    --source-language <tag>    Source language; default en-US
                                    --namespace <name>         Namespace; default demo
                                    --clan <name>              Clan; default imported
                                    --group <path>             Default group; default main
                                    --type <tag>               Default type; default sentence
                                    --status <tag>             Status override
                                    --key-style <style>        canonical (default) or entry

                                  Sync options:
                                    --root <dir>               Localization root; default Localization
                                    --target-language <tag>    Add a target language; repeatable
                                    --output <file>            Generated C# accessor catalog
                                    --catalog-namespace <ns>   C# namespace; default CliffFormat.Generated
                                    --class-name <name>        C# class name; default CliffStrings
                                    --prune                    Remove entries and groups no longer declared
                                    --dry-run                  Report changes without writing files
                                  """;

    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine(Usage);
            return 0;
        }

        switch (args[0])
        {
            case "--help" or "-h":
                Console.WriteLine(Usage);
                return 0;

            case "--version":
                Console.WriteLine(GetVersion());
                return 0;

            case "validate":
                return Validate(args);

            case "export":
                return Export(args);

            case "generate":
                return Generate(args);

            case "import":
                return Import(args);

            case "sync":
                return SyncCommand.Run(args);

            default:
                Console.Error.WriteLine($"error: unknown command '{args[0]}'.");
                Console.Error.WriteLine(Usage);
                return 2;
        }
    }

    private static int Validate(string[] args)
    {
        var files = new List<string>();
        bool tolerant = false;
        var options = new CliffValidateOptions();

        for (int index = 1; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--help" or "-h":
                    Console.WriteLine(Usage);
                    return 0;
                case "--tolerant":
                    tolerant = true;
                    break;
                case "--style":
                    options = options with { CheckStyle = true };
                    break;
                case "--check-layout":
                    options = options with { CheckLayout = true };
                    break;
                case "--check-width":
                    options = options with { CheckWidth = true };
                    break;
                case "--no-check-width":
                    options = options with { CheckWidth = false };
                    break;
                default:
                    if (args[index].StartsWith("--", StringComparison.Ordinal))
                    {
                        Console.Error.WriteLine($"error: unknown validate option '{args[index]}'.");
                        return 2;
                    }

                    files.Add(args[index]);
                    break;
            }
        }

        if (files.Count == 0)
        {
            Console.Error.WriteLine("error: validate requires at least one file path.");
            return 2;
        }

        try
        {
            var documents = files
                .Select(file => Cliff.Load(file, new CliffParseOptions { Tolerant = tolerant }))
                .ToList();
            foreach (CliffDocument document in documents)
            {
                WriteRepairs(document.Repairs);
            }

            IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.ValidateProject(documents, options);
            WriteDiagnostics(diagnostics);
            return diagnostics.HasErrors() ? 1 : 0;
        }
        catch (CliffFormatException exception)
        {
            WriteRepairs(exception.Repairs);
            Console.Error.WriteLine(FormatError(exception));
            return 1;
        }
    }

    private static int Generate(string[] args)
    {
        var files = new List<string>();
        bool tolerant = false;
        string generator = "csharp";
        string? output = null;
        string ns = "CliffFormat.Generated";
        string className = "CliffCatalog";

        for (int index = 1; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--help" or "-h":
                    Console.WriteLine(Usage);
                    return 0;
                case "--tolerant":
                    tolerant = true;
                    break;
                case "--generator":
                    if (!TryReadValue(args, ref index, "--generator", out generator))
                    {
                        return 2;
                    }

                    break;
                case "--output":
                    if (!TryReadValue(args, ref index, "--output", out output))
                    {
                        return 2;
                    }

                    break;
                case "--namespace":
                    if (!TryReadValue(args, ref index, "--namespace", out ns))
                    {
                        return 2;
                    }

                    break;
                case "--class-name":
                    if (!TryReadValue(args, ref index, "--class-name", out className))
                    {
                        return 2;
                    }

                    break;
                default:
                    if (args[index].StartsWith("--", StringComparison.Ordinal))
                    {
                        Console.Error.WriteLine($"error: unknown generate option '{args[index]}'.");
                        return 2;
                    }

                    files.Add(args[index]);
                    break;
            }
        }

        if (files.Count == 0)
        {
            Console.Error.WriteLine("error: generate requires at least one file path.");
            return 2;
        }

        try
        {
            var documents = files
                .Select(file => Cliff.Load(file, new CliffParseOptions { Tolerant = tolerant }))
                .ToList();
            foreach (CliffDocument document in documents)
            {
                WriteRepairs(document.Repairs);
            }

            IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.ValidateTranslationSet(documents);
            WriteDiagnostics(diagnostics);
            if (diagnostics.HasErrors())
            {
                return 1;
            }

            var set = CliffTranslationSet.Create(documents);
            GeneratedFile generated;
            switch (generator.Trim().ToLowerInvariant())
            {
                case "csharp":
                    generated = CSharpCatalogGenerator.Generate(set, new CatalogGenerationOptions
                    {
                        Namespace = ns,
                        ClassName = className
                    });
                    break;
                case "json":
                    generated = JsonCatalogGenerator.Generate(set);
                    break;
                default:
                    Console.Error.WriteLine($"error: unknown generator '{generator}'.");
                    return 2;
            }

            string path = output ?? generated.FileName;
            if (Directory.Exists(path))
            {
                path = Path.Combine(path, generated.FileName);
            }

            string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, generated.Content, new UTF8Encoding(false));
            Console.WriteLine($"wrote {path}");
            return 0;
        }
        catch (CliffFormatException exception)
        {
            WriteRepairs(exception.Repairs);
            Console.Error.WriteLine(FormatError(exception));
            return 1;
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                InvalidOperationException or
                ArgumentException)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
    }

    private static int Export(string[] args)
    {
        if (args.Length == 2 && args[1] is "--help" or "-h")
        {
            Console.WriteLine(Usage);
            return 0;
        }

        if (args.Length < 2)
        {
            Console.Error.WriteLine("error: export requires a file path.");
            return 2;
        }

        string file = args[1];
        string format = "resx";
        string output = ".";
        string? baseName = null;
        ResxKeyStyle keyStyle = ResxKeyStyle.CanonicalId;
        bool comments = true;
        bool tolerant = false;

        for (int index = 2; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--help" or "-h":
                    Console.WriteLine(Usage);
                    return 0;
                case "--format":
                    if (!TryReadValue(args, ref index, "--format", out format))
                    {
                        return 2;
                    }

                    break;

                case "--output":
                    if (!TryReadValue(args, ref index, "--output", out output))
                    {
                        return 2;
                    }

                    break;

                case "--base-name":
                    if (!TryReadValue(args, ref index, "--base-name", out baseName))
                    {
                        return 2;
                    }

                    break;

                case "--key-style":
                    if (!TryReadValue(args, ref index, "--key-style", out string style))
                    {
                        return 2;
                    }

                    switch (style)
                    {
                        case "canonical":
                        case "canonical-id":
                            keyStyle = ResxKeyStyle.CanonicalId;
                            break;
                        case "entry":
                        case "entry-id":
                            keyStyle = ResxKeyStyle.EntryId;
                            break;
                        default:
                            Console.Error.WriteLine($"error: unknown key style '{style}'.");
                            return 2;
                    }

                    break;

                case "--no-comments":
                    comments = false;
                    break;

                case "--tolerant":
                    tolerant = true;
                    break;

                default:
                    Console.Error.WriteLine($"error: unknown export option '{args[index]}'.");
                    return 2;
            }
        }

        if (FormatAlias(format) is null)
        {
            Console.Error.WriteLine($"error: unsupported export format '{format}'.");
            return 2;
        }

        try
        {
            CliffDocument document = Cliff.Load(
                file,
                new CliffParseOptions { Tolerant = tolerant });
            WriteRepairs(document.Repairs);
            IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(document);
            WriteDiagnostics(diagnostics);
            if (diagnostics.HasErrors())
            {
                return 1;
            }

            if (FormatAlias(format) != "resx")
            {
                IResourceConverter converter = CreateConverter(format);
                string content = converter.Write(document, new ResourceWriteOptions
                {
                    KeyStyle = keyStyle == ResxKeyStyle.EntryId
                        ? ResourceKeyStyle.EntryId
                        : ResourceKeyStyle.CanonicalId,
                    IncludeMetadata = comments
                });
                string path = output;
                if (Directory.Exists(output))
                {
                    path = Path.Combine(output, $"{baseName ?? document.Header.Clan}{converter.FileExtension}");
                }

                string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(path, content, new UTF8Encoding(false));
                Console.WriteLine($"wrote {path}");
                return 0;
            }

            var options = new ResxExportOptions
            {
                BaseName = baseName,
                KeyStyle = keyStyle,
                IncludeComments = comments,
                Validate = false
            };

            ResxExportResult result = ResxExporter.Export(document, options);
            Directory.CreateDirectory(output);

            foreach (ResxFile resx in result.Files)
            {
                string path = Path.Combine(output, resx.FileName);
                File.WriteAllText(path, resx.Content, new UTF8Encoding(false));
                Console.WriteLine($"wrote {path}");
            }

            return 0;
        }
        catch (CliffFormatException exception)
        {
            WriteRepairs(exception.Repairs);
            Console.Error.WriteLine(FormatError(exception));
            return 1;
        }
        catch (IOException exception)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
        catch (InvalidOperationException exception)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
    }

    private static int Import(string[] args)
    {
        if (args.Length == 2 && args[1] is "--help" or "-h")
        {
            Console.WriteLine(Usage);
            return 0;
        }

        if (args.Length < 2)
        {
            Console.Error.WriteLine("error: import requires a neutral RESX file.");
            return 2;
        }

        string neutral = args[1];
        string format = "resx";
        string? target = null;
        string? output = null;
        var options = new ResxImportOptions();

        for (int index = 2; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--help" or "-h":
                    Console.WriteLine(Usage);
                    return 0;
                case "--format":
                    if (!TryReadValue(args, ref index, "--format", out format))
                    {
                        return 2;
                    }

                    break;

                case "--target":
                    if (!TryReadValue(args, ref index, "--target", out string targetPath))
                    {
                        return 2;
                    }

                    target = targetPath;
                    break;

                case "--output":
                    if (!TryReadValue(args, ref index, "--output", out string outputPath))
                    {
                        return 2;
                    }

                    output = outputPath;
                    break;

                case "--target-language":
                    if (!TryReadValue(args, ref index, "--target-language", out string targetLanguage))
                    {
                        return 2;
                    }

                    options = options with { TargetLanguage = targetLanguage };
                    break;

                case "--source-language":
                    if (!TryReadValue(args, ref index, "--source-language", out string sourceLanguage))
                    {
                        return 2;
                    }

                    options = options with { SourceLanguage = sourceLanguage };
                    break;

                case "--namespace":
                    if (!TryReadValue(args, ref index, "--namespace", out string ns))
                    {
                        return 2;
                    }

                    options = options with { Namespace = ns };
                    break;

                case "--clan":
                    if (!TryReadValue(args, ref index, "--clan", out string clan))
                    {
                        return 2;
                    }

                    options = options with { Clan = clan };
                    break;

                case "--group":
                    if (!TryReadValue(args, ref index, "--group", out string group))
                    {
                        return 2;
                    }

                    options = options with { Group = group };
                    break;

                case "--type":
                    if (!TryReadValue(args, ref index, "--type", out string type))
                    {
                        return 2;
                    }

                    options = options with { Type = type };
                    break;

                case "--status":
                    if (!TryReadValue(args, ref index, "--status", out string status))
                    {
                        return 2;
                    }

                    options = options with { Status = status };
                    break;

                case "--key-style":
                    if (!TryReadValue(args, ref index, "--key-style", out string style))
                    {
                        return 2;
                    }

                    if (!TryParseKeyStyle(style, out ResxKeyStyle keyStyle))
                    {
                        Console.Error.WriteLine($"error: unknown key style '{style}'.");
                        return 2;
                    }

                    options = options with { KeyStyle = keyStyle };
                    break;

                default:
                    Console.Error.WriteLine($"error: unknown import option '{args[index]}'.");
                    return 2;
            }
        }

        if (output is null)
        {
            Console.Error.WriteLine("error: import requires --output <file>.");
            return 2;
        }

        if (FormatAlias(format) is null)
        {
            Console.Error.WriteLine($"error: unsupported import format '{format}'.");
            return 2;
        }

        if (FormatAlias(format) == "resx" &&
            target is null &&
            string.IsNullOrWhiteSpace(options.TargetLanguage))
        {
            Console.Error.WriteLine(
                "error: import requires --target-language when no --target file supplies the culture.");
            return 2;
        }

        try
        {
            CliffDocument imported;
            IReadOnlyList<CliffDiagnostic> importDiagnostics;
            if (FormatAlias(format) == "resx")
            {
                ResxImportResult result = ResxImporter.ImportFiles(neutral, target, options);
                imported = result.Document;
                importDiagnostics = result.Diagnostics;
            }
            else
            {
                IResourceConverter converter = CreateConverter(format);
                string resourceText = File.ReadAllText(neutral, new UTF8Encoding(false, true));
                var readOptions = new ResourceReadOptions
                {
                    Namespace = options.Namespace,
                    Clan = options.Clan,
                    SourceLanguage = options.SourceLanguage,
                    TargetLanguage = options.TargetLanguage ?? options.SourceLanguage,
                    Group = options.Group,
                    Type = options.Type,
                    Status = options.Status
                };
                ResourceReadResult result = converter.Read(resourceText, readOptions);
                imported = result.Document;
                importDiagnostics = result.Diagnostics;
            }

            foreach (CliffDiagnostic diagnostic in importDiagnostics)
            {
                Console.WriteLine(diagnostic);
            }

            IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(imported);
            WriteDiagnostics(diagnostics);
            if (diagnostics.HasErrors())
            {
                return 1;
            }

            string text = Cliff.Serialize(imported);
            string? directory = Path.GetDirectoryName(Path.GetFullPath(output));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(output, text, new UTF8Encoding(false));
            Console.WriteLine($"wrote {output}");
            return 0;
        }
        catch (CliffFormatException exception)
        {
            WriteRepairs(exception.Repairs);
            Console.Error.WriteLine(FormatError(exception));
            return 1;
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                InvalidOperationException or
                ArgumentException)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
    }

    private static string? FormatAlias(string format)
    {
        return format.Trim().ToLowerInvariant() switch
        {
            "resx" => "resx",
            "json" => "json",
            "yaml" or "yml" => "yaml",
            "csv" => "csv",
            "po" or "gettext" => "po",
            "xliff" or "xlf" => "xliff",
            "fluent" or "ftl" => "fluent",
            "android" => "android",
            "ios" or "strings" => "ios",
            _ => null
        };
    }

    private static IResourceConverter CreateConverter(string format)
    {
        return FormatAlias(format) switch
        {
            "json" => new JsonResourceConverter(),
            "yaml" => new YamlResourceConverter(),
            "csv" => new CsvResourceConverter(),
            "po" => new PoResourceConverter(),
            "xliff" => new XliffResourceConverter(),
            "fluent" => new FluentResourceConverter(),
            "android" => new AndroidResourceConverter(),
            "ios" => new IosResourceConverter(),
            _ => throw new ArgumentException($"Unsupported resource format '{format}'.", nameof(format))
        };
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

    private static bool TryReadValue(string[] args, ref int index, string option, out string value)
    {
        if (index + 1 >= args.Length)
        {
            Console.Error.WriteLine($"error: {option} requires a value.");
            value = string.Empty;
            return false;
        }

        value = args[++index];
        return true;
    }

    private static void WriteRepairs(IEnumerable<CliffRepair> repairs)
    {
        foreach (CliffRepair repair in repairs)
        {
            Console.WriteLine(repair);
        }

        int count = repairs.Count();
        if (count > 0)
        {
            Console.WriteLine($"{count} repair(s).");
        }
    }

    private static void WriteDiagnostics(IReadOnlyList<CliffDiagnostic> diagnostics)
    {
        foreach (CliffDiagnostic diagnostic in diagnostics)
        {
            Console.WriteLine(diagnostic);
        }

        int errors = diagnostics.Count(diagnostic => diagnostic.Severity == CliffSeverity.Error);
        int warnings = diagnostics.Count(diagnostic => diagnostic.Severity == CliffSeverity.Warning);
        Console.WriteLine($"{errors} error(s), {warnings} warning(s).");
    }

    private static string FormatError(CliffFormatException exception)
    {
        string location = exception.Line is null ? string.Empty : $"line {exception.Line}: ";
        var builder = new StringBuilder();
        builder.Append(location);
        builder.Append("error");
        if (!string.IsNullOrEmpty(exception.Code))
        {
            builder.Append(' ');
            builder.Append(exception.Code);
        }

        builder.Append(": ");
        builder.Append(exception.Message);
        if (!string.IsNullOrEmpty(exception.Text))
        {
            builder.AppendLine();
            builder.Append("  ");
            builder.Append(exception.Text);
        }

        return builder.ToString();
    }

    private static string GetVersion()
    {
        Assembly assembly = typeof(CliApplication).Assembly;
        string? informational =
            assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        string version = informational ?? assembly.GetName().Version?.ToString() ?? "0.0.0";
        int plus = version.IndexOf('+', StringComparison.Ordinal);
        return plus >= 0 ? version[..plus] : version;
    }
}
