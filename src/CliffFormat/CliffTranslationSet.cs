using System.Collections.ObjectModel;

namespace CliffFormat;

/// <summary>
///     Represents a multi-language translation project built from CLIFF documents.
/// </summary>
public sealed class CliffTranslationSet
{
    private CliffTranslationSet(
        IReadOnlyList<CliffDocument> documents,
        IReadOnlyList<CliffTranslationUnit> units,
        IReadOnlyList<string> cultures,
        IReadOnlyList<CliffDiagnostic> diagnostics)
    {
        Documents = documents.ToList().AsReadOnly();
        Units = units.ToList().AsReadOnly();
        Cultures = cultures.ToList().AsReadOnly();
        Diagnostics = diagnostics.ToList().AsReadOnly();
    }

    /// <summary>
    ///     Gets the source documents.
    /// </summary>
    public IReadOnlyList<CliffDocument> Documents { get; }

    /// <summary>
    ///     Gets the merged units, ordered by canonical ID.
    /// </summary>
    public IReadOnlyList<CliffTranslationUnit> Units { get; }

    /// <summary>
    ///     Gets the source and target cultures, source first.
    /// </summary>
    public IReadOnlyList<string> Cultures { get; }

    /// <summary>
    ///     Gets cross-document diagnostics.
    /// </summary>
    public IReadOnlyList<CliffDiagnostic> Diagnostics { get; }

    /// <summary>
    ///     Builds a translation set and reports key, source, culture and placeholder
    ///     mismatches.
    /// </summary>
    /// <param name="documents">The documents that form one translation set.</param>
    /// <returns>The merged units, cultures and cross-document diagnostics.</returns>
    public static CliffTranslationSet Create(IEnumerable<CliffDocument> documents)
    {
        Guard.NotNull(documents, nameof(documents));

        var list = documents.ToList();
        var diagnostics = new List<CliffDiagnostic>();
        var units = new Dictionary<string, UnitBuilder>(StringComparer.Ordinal);
        var documentInfos = new List<DocumentInfo>();

        foreach (CliffDocument document in list)
        {
            CliffHeader header = document.Header;
            var keys = new HashSet<string>(StringComparer.Ordinal);

            foreach (CliffGroup group in document.Groups)
            {
                foreach (CliffEntry entry in group.Entries)
                {
                    string canonical = $"{header.Namespace}.{header.Clan}.{group.Path}.{entry.Id}";
                    keys.Add(canonical);

                    if (!units.TryGetValue(canonical, out UnitBuilder? unit))
                    {
                        unit = new UnitBuilder(
                            canonical,
                            header.Namespace,
                            header.Clan,
                            header.SourceLanguage,
                            entry.Source);
                        units.Add(canonical, unit);
                    }
                    else
                    {
                        if (!string.Equals(unit.Source, entry.Source, StringComparison.Ordinal))
                        {
                            diagnostics.Add(CliffDiagnostic.Error(
                                CliffDiagnosticCodes.TranslationSet,
                                $"Source text for '{canonical}' differs in '{document.Path ?? "(in-memory)"}'.",
                                entry.Line));
                        }

                        if (!string.Equals(unit.SourceLanguage, header.SourceLanguage,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            diagnostics.Add(CliffDiagnostic.Error(
                                CliffDiagnosticCodes.TranslationSet,
                                $"Source language for '{canonical}' differs in '{document.Path ?? "(in-memory)"}'.",
                                entry.Line));
                        }
                    }

                    string targetLanguage = header.TargetLanguage;
                    if (string.IsNullOrWhiteSpace(targetLanguage))
                    {
                        diagnostics.Add(CliffDiagnostic.Error(
                            CliffDiagnosticCodes.TranslationSet,
                            $"Entry '{canonical}' has no target language.",
                            entry.Line));
                        continue;
                    }

                    if (!unit.SeenTargets.Add(targetLanguage))
                    {
                        diagnostics.Add(CliffDiagnostic.Error(
                            CliffDiagnosticCodes.TranslationSet,
                            $"Target language '{targetLanguage}' appears more than once for '{canonical}' in '{document.Path ?? "(in-memory)"}'.",
                            entry.Line));
                    }
                    else if (entry.Target is not null)
                    {
                        unit.Targets.Add(targetLanguage, entry.Target);
                    }
                }
            }

            documentInfos.Add(new DocumentInfo(
                header.Namespace,
                header.Clan,
                header.SourceLanguage,
                header.TargetLanguage,
                document.Path,
                keys));
        }

        foreach (IGrouping<string, DocumentInfo> group in documentInfos.GroupBy(
                     info => $"{info.Namespace}\u001F{info.Clan}\u001F{info.SourceLanguage}",
                     StringComparer.Ordinal))
        {
            foreach (IGrouping<string, DocumentInfo> duplicate in group
                         .GroupBy(info => info.TargetLanguage, StringComparer.OrdinalIgnoreCase)
                         .Where(targetGroup => targetGroup.Count() > 1))
            {
                diagnostics.Add(CliffDiagnostic.Error(
                    CliffDiagnosticCodes.TranslationSet,
                    $"Target language '{duplicate.Key}' appears in more than one document."));
            }

            var allKeys = new HashSet<string>(group.SelectMany(info => info.Keys), StringComparer.Ordinal);
            foreach (DocumentInfo info in group)
            {
                foreach (string missing in allKeys.Except(info.Keys, StringComparer.Ordinal))
                {
                    diagnostics.Add(CliffDiagnostic.Error(
                        CliffDiagnosticCodes.TranslationSet,
                        $"Key '{missing}' is missing from target language '{info.TargetLanguage}' in '{info.Path ?? "(in-memory)"}'."));
                }
            }
        }

        var unitList = new List<CliffTranslationUnit>();
        foreach (KeyValuePair<string, UnitBuilder> pair in units.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            UnitBuilder unit = pair.Value;
            HashSet<string> sourcePlaceholders = CliffPlaceholders.Extract(unit.Source);
            foreach (KeyValuePair<string, string> target in unit.Targets)
            {
                HashSet<string> targetPlaceholders = CliffPlaceholders.Extract(target.Value);
                if (!sourcePlaceholders.SetEquals(targetPlaceholders))
                {
                    string? path = documentInfos
                        .FirstOrDefault(info =>
                            string.Equals(info.Namespace, unit.Namespace, StringComparison.Ordinal) &&
                            string.Equals(info.Clan, unit.Clan, StringComparison.Ordinal) &&
                            string.Equals(info.TargetLanguage, target.Key, StringComparison.OrdinalIgnoreCase))
                        ?.Path;
                    diagnostics.Add(CliffDiagnostic.Error(
                        CliffDiagnosticCodes.TranslationSet,
                        $"Placeholders for '{unit.CanonicalId}' differ in '{target.Key}'" +
                        (string.IsNullOrEmpty(path) ? "." : $" ({path}).")));
                }
            }

            unitList.Add(unit.ToUnit());
        }

        var cultures = new List<string>();
        foreach (string language in list.Select(document => document.Header.SourceLanguage)
                     .Concat(list.Select(document => document.Header.TargetLanguage))
                     .Concat(unitList.SelectMany(unit => unit.Targets.Keys)))
        {
            if (!string.IsNullOrWhiteSpace(language) &&
                !cultures.Contains(language, StringComparer.OrdinalIgnoreCase))
            {
                cultures.Add(language);
            }
        }

        return new CliffTranslationSet(list, unitList, cultures, diagnostics);
    }

    /// <summary>
    ///     Loads CLIFF files and builds their translation set.
    /// </summary>
    /// <param name="paths">The file paths.</param>
    /// <returns>The translation set and its diagnostics.</returns>
    public static CliffTranslationSet Load(IEnumerable<string> paths)
    {
        return Create(Cliff.LoadAll(paths));
    }

    /// <summary>
    ///     Loads every matching CLIFF file under a directory and builds their
    ///     translation set.
    /// </summary>
    /// <param name="directory">The root directory.</param>
    /// <param name="searchPattern">The file pattern. The default is <c>*.cliff</c>.</param>
    /// <param name="searchOption">Whether to search subdirectories.</param>
    /// <returns>The translation set and its diagnostics.</returns>
    public static CliffTranslationSet LoadDirectory(
        string directory,
        string searchPattern = "*.cliff",
        SearchOption searchOption = SearchOption.AllDirectories)
    {
        return Create(Cliff.LoadDirectory(directory, searchPattern, searchOption));
    }

    private sealed class UnitBuilder(
        string canonicalId,
        string ns,
        string clan,
        string sourceLanguage,
        string source)
    {
        public string CanonicalId { get; } = canonicalId;
        public string Namespace { get; } = ns;
        public string Clan { get; } = clan;
        public string SourceLanguage { get; } = sourceLanguage;
        public string Source { get; } = source;
        public HashSet<string> SeenTargets { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Targets { get; } = new(StringComparer.OrdinalIgnoreCase);

        public CliffTranslationUnit ToUnit()
        {
            return new CliffTranslationUnit(CanonicalId, Namespace, Clan, SourceLanguage, Source,
                new ReadOnlyDictionary<string, string>(Targets));
        }
    }

    private sealed record DocumentInfo(
        string Namespace,
        string Clan,
        string SourceLanguage,
        string TargetLanguage,
        string? Path,
        HashSet<string> Keys);
}
