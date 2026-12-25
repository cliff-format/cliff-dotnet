using System.Globalization;
using System.Text;
using CliffFormat.Generators;
using CliffFormat.I18n;
using Microsoft.CodeAnalysis.CSharp;

namespace CliffFormat.Cli;

/// <summary>
///     Generates CLIFF documents from C# authoring declarations and merges them
///     into the localization tree.
/// </summary>
internal static class SyncCommand
{
    internal static int Run(string[] args)
    {
        var inputs = new List<string>();
        var targetLanguages = new List<string>();
        string root = "Localization";
        string? output = null;
        string catalogNamespace = "CliffFormat.Generated";
        string className = "CliffStrings";
        bool prune = false;
        bool dryRun = false;

        for (int index = 1; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--help" or "-h":
                    Console.WriteLine(CliApplication.Usage);
                    return 0;
                case "--root":
                    if (!TryReadValue(args, ref index, "--root", out root))
                    {
                        return 2;
                    }

                    break;
                case "--target-language":
                    if (!TryReadValue(args, ref index, "--target-language", out string language))
                    {
                        return 2;
                    }

                    targetLanguages.Add(language);
                    break;
                case "--output":
                    if (!TryReadValue(args, ref index, "--output", out output))
                    {
                        return 2;
                    }

                    break;
                case "--catalog-namespace":
                    if (!TryReadValue(args, ref index, "--catalog-namespace", out catalogNamespace))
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
                case "--prune":
                    prune = true;
                    break;
                case "--dry-run":
                    dryRun = true;
                    break;
                default:
                    if (args[index].StartsWith("--", StringComparison.Ordinal))
                    {
                        Console.Error.WriteLine($"error: unknown sync option '{args[index]}'.");
                        return 2;
                    }

                    inputs.Add(args[index]);
                    break;
            }
        }

        if (inputs.Count == 0)
        {
            Console.Error.WriteLine("error: sync requires at least one source path.");
            return 2;
        }

        if (string.IsNullOrWhiteSpace(root))
        {
            Console.Error.WriteLine("error: --root cannot be empty.");
            return 2;
        }

        if (output is not null && string.IsNullOrWhiteSpace(output))
        {
            Console.Error.WriteLine("error: --output cannot be empty.");
            return 2;
        }

        if (!IsValidIdentifier(className))
        {
            Console.Error.WriteLine($"error: '{className}' is not a valid C# class name.");
            return 2;
        }

        if (!IsValidNamespace(catalogNamespace))
        {
            Console.Error.WriteLine($"error: '{catalogNamespace}' is not a valid C# namespace.");
            return 2;
        }

        var inputErrors = new List<string>();
        List<string> files = ExpandInputs(inputs, inputErrors);
        foreach (string error in inputErrors)
        {
            Console.Error.WriteLine($"error: {error}.");
        }

        if (inputErrors.Count > 0)
        {
            return 2;
        }

        files.Sort(StringComparer.Ordinal);
        ScanResult scan = AuthoringScanner.Scan(files);
        foreach (ScanDiagnostic diagnostic in scan.Diagnostics)
        {
            Console.Error.WriteLine(diagnostic);
        }

        if (scan.HasErrors)
        {
            return 1;
        }

        if (scan.Catalogs.Count == 0)
        {
            Console.Error.WriteLine("error: no [CliffCatalog] declarations were found.");
            return 1;
        }

        scan.Catalogs.Sort(static (left, right) =>
        {
            int byNamespace = string.CompareOrdinal(left.Namespace, right.Namespace);
            return byNamespace != 0 ? byNamespace : string.CompareOrdinal(left.Clan, right.Clan);
        });

        IGrouping<string, CatalogDeclaration>? duplicateClan = scan.Catalogs
            .GroupBy(catalog => catalog.Clan, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateClan is not null)
        {
            CatalogDeclaration first = duplicateClan.First();
            Console.Error.WriteLine(
                $"error: clan '{duplicateClan.Key}' is declared by more than one catalog; " +
                $"the first declaration is at {first.File}({first.Line}).");
            return 1;
        }

        var sourceLanguages = scan.Catalogs
            .Select(catalog => catalog.SourceLanguage ?? "en-US")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (sourceLanguages.Count > 1)
        {
            Console.Error.WriteLine(
                "error: every catalog must use the same source language; found " +
                string.Join(", ", sourceLanguages) + ".");
            return 1;
        }

        string sourceLanguage = sourceLanguages[0];
        var languages = new List<string>();
        foreach (string language in targetLanguages)
        {
            if (!AddLanguage(languages, language, sourceLanguage))
            {
                return 2;
            }
        }

        foreach (string directory in ExistingLanguageDirectories(root))
        {
            AddLanguage(languages, directory, sourceLanguage);
        }

        languages.Sort(StringComparer.Ordinal);
        var generationDocuments = new List<CliffDocument>();
        foreach (CatalogDeclaration catalog in scan.Catalogs)
        {
            catalog.SourceLanguage ??= sourceLanguage;
            CliffDocument declaredSource = BuildDocument(catalog, sourceLanguage);
            CliffDocument? mergedSource = WriteDocument(root, declaredSource, prune, dryRun);
            if (mergedSource is null)
            {
                return 1;
            }

            generationDocuments.Add(BuildGenerationDocument(declaredSource, mergedSource));
            foreach (string language in languages)
            {
                CliffDocument declaredTarget = BuildDocument(catalog, language);
                CliffDocument? mergedTarget = WriteDocument(root, declaredTarget, prune, dryRun);
                if (mergedTarget is null)
                {
                    return 1;
                }

                generationDocuments.Add(BuildGenerationDocument(declaredTarget, mergedTarget));
            }
        }

        if (output is null)
        {
            return 0;
        }

        var set = CliffTranslationSet.Create(generationDocuments);
        foreach (CliffDiagnostic diagnostic in set.Diagnostics)
        {
            Console.Error.WriteLine(diagnostic);
        }

        if (set.Diagnostics.Any(diagnostic => diagnostic.Severity == CliffSeverity.Error))
        {
            return 1;
        }

        string path = Directory.Exists(output)
            ? Path.Combine(output, className + ".g.cs")
            : output;
        GeneratedFile generated = CSharpCatalogGenerator.Generate(set, new CatalogGenerationOptions
        {
            Namespace = catalogNamespace,
            ClassName = className,
            Nested = true,
            GenerateConstants = false,
            FileName = Path.GetFileName(path)
        });

        if (!dryRun)
        {
            try
            {
                string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(path, generated.Content, new UTF8Encoding(false));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"{path}: {exception.Message}");
                return 1;
            }
        }

        Console.WriteLine($"{(dryRun ? "would generate" : "generated")} {path}");
        return 0;
    }

    /// <summary>
    ///     Builds the declared document for one language. Entries carry no target
    ///     and no status; the merge and status pass fill both.
    /// </summary>
    private static CliffDocument BuildDocument(CatalogDeclaration catalog, string language)
    {
        var document = new CliffDocument { SpecVersion = CliffVersion.Current };
        document.Header.Namespace = catalog.Namespace;
        document.Header.Clan = catalog.Clan;
        document.Header.SourceLanguage = catalog.SourceLanguage ?? "en-US";
        document.Header.TargetLanguage = language;
        document.Header.VariantTag = "standard";
        document.Header.Title = catalog.Title;
        document.Header.Info = catalog.Info;
        document.Header.Standard = catalog.Standard;
        foreach (string dependency in catalog.Dependencies)
        {
            document.Header.Dependencies.Add(dependency);
        }

        foreach (GroupDeclaration groupDeclaration in catalog.Groups)
        {
            bool hasParent = catalog.Groups.Any(parent =>
                groupDeclaration.Path.StartsWith(parent.Path + ".", StringComparison.Ordinal));

            var group = new CliffGroup
            {
                Path = groupDeclaration.Path,
                Type = groupDeclaration.Type ?? (hasParent ? null : catalog.DefaultType ?? "sentence"),
                Context = groupDeclaration.Context,
                MaxWidth = groupDeclaration.MaxWidth
            };
            foreach (string emotion in groupDeclaration.Emotions)
            {
                group.Emotions.Add(emotion);
            }

            foreach (MessageDeclaration message in groupDeclaration.Messages)
            {
                var entry = new CliffEntry
                {
                    Id = message.Id,
                    Source = message.Source,
                    Type = message.Type,
                    Context = message.Context,
                    MaxWidth = message.MaxWidth
                };
                foreach (string emotion in message.Emotions)
                {
                    entry.Emotions.Add(emotion);
                }

                if (message.Reference.Length > 0)
                {
                    entry.References.Add(message.Reference);
                }

                group.Entries.Add(entry);
            }

            document.Groups.Add(group);
        }

        return document;
    }

    /// <summary>
    ///     Merges one declared document into the localization tree and returns the
    ///     document whose translations feed the generated catalog.
    /// </summary>
    private static CliffDocument? WriteDocument(
        string root,
        CliffDocument incoming,
        bool prune,
        bool dryRun)
    {
        string path = CliffCatalogFile.PathFor(root, incoming);
        string? existingText;
        try
        {
            existingText = File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"{path}: {exception.Message}");
            return null;
        }

        CliffDocument result;
        int added;
        int updated;
        int kept;

        if (existingText is null)
        {
            result = incoming;
            foreach (CliffGroup group in result.Groups)
            {
                foreach (CliffEntry entry in group.Entries)
                {
                    entry.Status ??= entry.Target is null ? "initial" : "translated";
                }
            }

            added = result.Groups.Sum(group => group.Entries.Count);
            updated = 0;
            kept = 0;
        }
        else
        {
            CliffDocument existing;
            try
            {
                existing = Cliff.Load(path);
            }
            catch (Exception exception) when (
                exception is CliffFormatException or IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"{path}: {exception.Message}");
                return null;
            }

            IReadOnlyList<CliffDiagnostic> existingValidation = Cliff.Validate(existing);
            foreach (CliffDiagnostic diagnostic in existingValidation.Where(diagnostic =>
                         diagnostic.Severity == CliffSeverity.Error))
            {
                Console.Error.WriteLine($"{path}: {diagnostic}");
            }

            if (existingValidation.Any(diagnostic => diagnostic.Severity == CliffSeverity.Error))
            {
                return null;
            }

            if (existing.SpecVersion != CliffVersion.V1_2)
            {
                // Older catalogs materialize the closest declared default on each group.
                var byPath = incoming.Groups.ToDictionary(g => g.Path, StringComparer.Ordinal);
                foreach (var child in incoming.Groups.OrderBy(g => g.Path.Length))
                {
                    int dot = child.Path.LastIndexOf('.');
                    if (dot < 0 || !byPath.TryGetValue(child.Path[..dot], out var parent))
                    {
                        continue;
                    }

                    child.Type ??= parent.Type;
                    child.Context ??= parent.Context;
                    child.MaxWidth ??= parent.MaxWidth;
                    if (child.Emotions.Count == 0)
                    {
                        foreach (string tag in parent.Emotions)
                        {
                            child.Emotions.Add(tag);
                        }
                    }
                }
            }

            CliffCatalogMergeResult merge;
            try
            {
                merge = CliffCatalogFile.Merge(
                    existing,
                    incoming,
                    new CliffCatalogMergeOptions
                    {
                        KeepMissing = !prune,
                        AddNew = true,
                        UpdateSource = true,
                        OverwriteReviewed = false,
                        Validate = false
                    });
            }
            catch (CliffI18nException exception)
            {
                Console.Error.WriteLine($"{path}: {exception.Message}");
                return null;
            }

            result = merge.Document;
            added = merge.Added;
            updated = merge.Updated;
            kept = merge.Kept;

            ApplyDeclaredMetadata(result, incoming);
            ApplyDeclaredHeader(result, incoming);
            if (prune)
            {
                RemoveUndeclaredGroups(result, incoming);
            }

            foreach (CliffI18nDiagnostic diagnostic in merge.Diagnostics)
            {
                if (diagnostic.Severity == CliffSeverity.Warning)
                {
                    Console.Error.WriteLine(diagnostic);
                }
            }
        }

        ReconcileStatuses(result);
        IReadOnlyList<CliffDiagnostic> validation = Cliff.Validate(result);
        foreach (CliffDiagnostic diagnostic in
                 validation.Where(diagnostic => diagnostic.Severity == CliffSeverity.Error))
        {
            Console.Error.WriteLine(diagnostic);
        }

        if (validation.Any(diagnostic => diagnostic.Severity == CliffSeverity.Error))
        {
            return null;
        }

        string text;
        try
        {
            text = Cliff.Serialize(result);
        }
        catch (CliffFormatException exception)
        {
            Console.Error.WriteLine($"{path}: {exception.Message}");
            return null;
        }

        if (string.Equals(existingText, text, StringComparison.Ordinal))
        {
            Console.WriteLine($"unchanged {path}");
            return result;
        }

        if (!dryRun)
        {
            try
            {
                string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(path, text, new UTF8Encoding(false));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"{path}: {exception.Message}");
                return null;
            }
        }

        Console.WriteLine(
            $"{(dryRun ? "would write" : "wrote")} {path} ({added} added, {updated} updated, {kept} kept)");
        return result;
    }

    /// <summary>
    ///     Makes group and entry metadata follow the declaration, including
    ///     clearing values that the declaration no longer sets.
    /// </summary>
    private static void ApplyDeclaredMetadata(CliffDocument target, CliffDocument declared)
    {
        // Source attributes do not express replace or clear. Preserve authored operations.
        bool ShouldUpdate(IDictionary<string, string> operations, string field, bool present)
        {
            if (target.SpecVersion != CliffVersion.V1_2 || !operations.TryGetValue(field, out string? op))
            {
                return true;
            }

            return present && op != "clear";
        }

        var groups = target.Groups.ToDictionary(group => group.Path, StringComparer.Ordinal);
        foreach (CliffGroup declaredGroup in declared.Groups)
        {
            if (!groups.TryGetValue(declaredGroup.Path, out CliffGroup? group))
            {
                continue;
            }

            var entries = group.Entries.ToDictionary(entry => entry.Id, StringComparer.Ordinal);
            if (ShouldUpdate(group.Operations, "type", declaredGroup.Type is not null))
            {
                group.Type = declaredGroup.Type;
            }

            if (ShouldUpdate(group.Operations, "context", declaredGroup.Context is not null))
            {
                group.Context = declaredGroup.Context;
            }

            if (ShouldUpdate(group.Operations, "max-width", declaredGroup.MaxWidth.HasValue))
            {
                group.MaxWidth = declaredGroup.MaxWidth;
            }

            if (ShouldUpdate(group.Operations, "emotion", declaredGroup.Emotions.Count > 0))
            {
                group.Emotions.Clear();
                foreach (string emotion in declaredGroup.Emotions)
                {
                    group.Emotions.Add(emotion);
                }
            }

            foreach (CliffEntry declaredEntry in declaredGroup.Entries)
            {
                if (!entries.TryGetValue(declaredEntry.Id, out CliffEntry? entry))
                {
                    continue;
                }

                if (ShouldUpdate(entry.Operations, "type", declaredEntry.Type is not null))
                {
                    entry.Type = declaredEntry.Type;
                }

                if (ShouldUpdate(entry.Operations, "context", declaredEntry.Context is not null))
                {
                    entry.Context = declaredEntry.Context;
                }

                if (ShouldUpdate(entry.Operations, "max-width", declaredEntry.MaxWidth.HasValue))
                {
                    entry.MaxWidth = declaredEntry.MaxWidth;
                }

                if (ShouldUpdate(entry.Operations, "emotion", declaredEntry.Emotions.Count > 0))
                {
                    entry.Emotions.Clear();
                    foreach (string emotion in declaredEntry.Emotions)
                    {
                        entry.Emotions.Add(emotion);
                    }
                }

                entry.References.Clear();
                foreach (string reference in declaredEntry.References)
                {
                    entry.References.Add(reference);
                }
            }
        }
    }

    /// <summary>
    ///     Makes header metadata follow the declaration, including clearing values
    ///     that the declaration no longer sets.
    /// </summary>
    private static void ApplyDeclaredHeader(CliffDocument target, CliffDocument declared)
    {
        target.Header.Title = declared.Header.Title;
        target.Header.Info = declared.Header.Info;
        target.Header.Standard = declared.Header.Standard;
        target.Header.Dependencies.Clear();
        foreach (string dependency in declared.Header.Dependencies)
        {
            target.Header.Dependencies.Add(dependency);
        }
    }

    /// <summary>
    ///     Derives <c>initial</c> and <c>translated</c> from target presence.
    ///     Reviewed and final states are left alone.
    /// </summary>
    private static void ReconcileStatuses(CliffDocument document)
    {
        foreach (CliffGroup group in document.Groups)
        {
            foreach (CliffEntry entry in group.Entries)
            {
                bool hasTarget = document.SpecVersion == CliffVersion.V1_2
                    ? entry.Target is not null : !string.IsNullOrEmpty(entry.Target);
                if (string.IsNullOrEmpty(entry.Status))
                {
                    entry.Status = hasTarget ? "translated" : "initial";
                }
                else if (string.Equals(entry.Status, "initial", StringComparison.Ordinal) &&
                         hasTarget)
                {
                    entry.Status = "translated";
                }
            }
        }
    }

    /// <summary>
    ///     Removes groups that the declaration no longer contains. Only called
    ///     when <c>--prune</c> is set.
    /// </summary>
    private static void RemoveUndeclaredGroups(CliffDocument document, CliffDocument declared)
    {
        var paths = new HashSet<string>(
            declared.Groups.Select(group => group.Path),
            StringComparer.Ordinal);
        for (int index = document.Groups.Count - 1; index >= 0; index--)
        {
            if (!paths.Contains(document.Groups[index].Path))
            {
                document.Groups.RemoveAt(index);
            }
        }
    }

    /// <summary>
    ///     Copies declared entries and their merged translations into a document
    ///     for <see cref="CliffTranslationSet" />. Undeclared entries are ignored.
    /// </summary>
    private static CliffDocument BuildGenerationDocument(CliffDocument declared, CliffDocument merged)
    {
        var document = new CliffDocument { SpecVersion = merged.SpecVersion };
        CopyHeader(merged.Header, document.Header);
        var mergedGroups = merged.Groups.ToDictionary(group => group.Path, StringComparer.Ordinal);
        foreach (CliffGroup declaredGroup in declared.Groups)
        {
            mergedGroups.TryGetValue(declaredGroup.Path, out CliffGroup? mergedGroup);
            var mergedEntries = mergedGroup?.Entries.ToDictionary(
                entry => entry.Id,
                StringComparer.Ordinal);
            var group = new CliffGroup
            {
                Path = declaredGroup.Path,
                Format = mergedGroup?.Format,
                Type = (mergedGroup ?? declaredGroup).Type,
                Context = (mergedGroup ?? declaredGroup).Context,
                MaxWidth = (mergedGroup ?? declaredGroup).MaxWidth
            };
            foreach (string emotion in (mergedGroup ?? declaredGroup).Emotions)
            {
                group.Emotions.Add(emotion);
            }

            foreach (CliffEntry declaredEntry in declaredGroup.Entries)
            {
                CliffEntry? mergedEntry = null;
                mergedEntries?.TryGetValue(declaredEntry.Id, out mergedEntry);
                var entry = new CliffEntry
                {
                    Id = declaredEntry.Id,
                    Format = mergedEntry?.Format,
                    Source = mergedEntry?.Source ?? declaredEntry.Source,
                    Type = mergedEntry?.Type ?? declaredEntry.Type,
                    Context = mergedEntry?.Context ?? declaredEntry.Context,
                    MaxWidth = mergedEntry?.MaxWidth ?? declaredEntry.MaxWidth,
                    Target = mergedEntry?.Target,
                    Status = mergedEntry?.Status,
                    Reviewer = mergedEntry?.Reviewer
                };
                foreach (string emotion in (mergedEntry ?? declaredEntry).Emotions)
                {
                    entry.Emotions.Add(emotion);
                }

                foreach (string reference in declaredEntry.References)
                {
                    entry.References.Add(reference);
                }

                if (mergedEntry is not null)
                {
                    foreach (var op in mergedEntry.Operations)
                    {
                        entry.Operations[op.Key] = op.Value;
                    }
                }
                group.Entries.Add(entry);
            }
            if (mergedGroup is not null)
            {
                foreach (var op in mergedGroup.Operations)
                {
                    group.Operations[op.Key] = op.Value;
                }
            }
            document.Groups.Add(group);
        }

        return document;
    }

    private static void CopyHeader(CliffHeader source, CliffHeader target)
    {
        target.Format = source.Format;
        foreach (var pair in source.Operations)
        {
            target.Operations[pair.Key] = pair.Value;
        }

        target.Namespace = source.Namespace;
        target.Clan = source.Clan;
        target.SourceLanguage = source.SourceLanguage;
        target.TargetLanguage = source.TargetLanguage;
        target.Version = source.Version;
        target.VariantTag = source.VariantTag;
        target.Title = source.Title;
        target.Info = source.Info;
        target.Standard = source.Standard;
        foreach (string dependency in source.Dependencies)
        {
            target.Dependencies.Add(dependency);
        }

        foreach (KeyValuePair<string, string> extension in source.Extensions)
        {
            target.Extensions[extension.Key] = extension.Value;
        }
    }

    private static IEnumerable<string> ExistingLanguageDirectories(string root)
    {
        if (!Directory.Exists(root))
        {
            yield break;
        }

        foreach (string directory in Directory.GetDirectories(root))
        {
            string name = Path.GetFileName(directory);
            if (IsCulture(name))
            {
                yield return name;
            }
        }
    }

    private static bool AddLanguage(List<string> languages, string language, string sourceLanguage)
    {
        if (!IsCulture(language))
        {
            Console.Error.WriteLine($"error: '{language}' is not a known culture.");
            return false;
        }

        if (string.Equals(language, sourceLanguage, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!languages.Any(item => string.Equals(item, language, StringComparison.OrdinalIgnoreCase)))
        {
            languages.Add(language);
        }

        return true;
    }

    private static bool IsCulture(string language)
    {
        try
        {
            _ = CultureInfo.GetCultureInfo(language);
            return true;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }

    private static List<string> ExpandInputs(IEnumerable<string> inputs, ICollection<string> errors)
    {
        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string input in inputs)
        {
            if (Directory.Exists(input))
            {
                try
                {
                    foreach (string file in Directory.EnumerateFiles(input, "*.cs", SearchOption.AllDirectories))
                    {
                        if (!IsBuildOutput(file) && seen.Add(file))
                        {
                            files.Add(file);
                        }
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    errors.Add($"input '{input}' could not be read: {exception.Message}");
                }

                continue;
            }

            if (File.Exists(input))
            {
                if (seen.Add(input))
                {
                    files.Add(input);
                }

                continue;
            }

            errors.Add($"input '{input}' does not exist");
        }

        return files;
    }

    private static bool IsBuildOutput(string file)
    {
        string[] segments = Path.GetRelativePath(Directory.GetCurrentDirectory(), file)
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return segments.Any(segment =>
            string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase));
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

    private static bool IsValidIdentifier(string value)
    {
        return SyntaxFacts.IsValidIdentifier(value);
    }

    private static bool IsValidNamespace(string value)
    {
        string[] segments = value.Split('.');
        return segments.Length > 0 && segments.All(SyntaxFacts.IsValidIdentifier);
    }
}
