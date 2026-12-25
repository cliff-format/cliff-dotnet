using System.Globalization;

namespace CliffFormat.I18n;

/// <summary>
///     A CLIFF-native runtime catalog: loads documents, resolves scoped entry IDs,
///     renders with locale and source fallback, and reports diagnostics.
/// </summary>
public sealed class CliffI18n
{
    private static readonly IReadOnlyDictionary<string, string> EmptyExtensions =
        new Dictionary<string, string>(StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, object?> EmptyParameters =
        new Dictionary<string, object?>(StringComparer.Ordinal);

    private readonly Dictionary<string, List<CliffMessageRecord>> _byCanonical = new(StringComparer.Ordinal);
    private readonly IcuFunctionRegistry _defaultFunctions = IcuFunctionRegistry.CreateDefault();
    private readonly List<CliffI18nDiagnostic> _diagnostics = [];
    private readonly List<CliffDocument> _documents = [];
    private readonly CliffI18nOptions _options;
    private readonly List<CliffMessageRecord> _records = [];
    private readonly HashSet<string> _reportedFallbacks = new(StringComparer.Ordinal);

    /// <summary>
    ///     Initializes a runtime from options.
    /// </summary>
    /// <param name="options">The runtime options.</param>
    public CliffI18n(CliffI18nOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        Locale = RequireLanguageTag(options.Locale, nameof(options.Locale));
        if (options.FallbackLocale is not null)
        {
            _ = RequireLanguageTag(options.FallbackLocale, nameof(options.FallbackLocale));
        }

        foreach (CliffDocument document in options.Resources)
        {
            Add(document);
        }
    }

    /// <summary>
    ///     Gets the active locale.
    /// </summary>
    public string Locale { get; private set; }

    /// <summary>
    ///     Gets the fallback locale.
    /// </summary>
    public string? FallbackLocale => _options.FallbackLocale;

    /// <summary>
    ///     Gets the loaded documents in load order.
    /// </summary>
    public IReadOnlyList<CliffDocument> Documents => _documents;

    /// <summary>
    ///     Creates a runtime from options.
    /// </summary>
    /// <param name="options">The runtime options.</param>
    public static CliffI18n Create(CliffI18nOptions options)
    {
        return new CliffI18n(options);
    }

    /// <summary>
    ///     Changes the active locale.
    /// </summary>
    /// <param name="locale">A BCP 47 language tag.</param>
    public void SetLocale(string locale)
    {
        Locale = RequireLanguageTag(locale, nameof(locale));
    }

    /// <summary>
    ///     Creates a scope for a namespace and clan.
    /// </summary>
    /// <param name="namespace">The namespace.</param>
    /// <param name="clan">The clan.</param>
    /// <param name="group">An optional group prefix.</param>
    public CliffScope Scope(string @namespace, string clan, string? group = null)
    {
        if (!CliffIdentifier.IsValidName(@namespace))
        {
            throw new ArgumentException($"'{@namespace}' is not a valid CLIFF namespace.", nameof(@namespace));
        }

        if (!CliffIdentifier.IsValidName(clan))
        {
            throw new ArgumentException($"'{clan}' is not a valid CLIFF clan.", nameof(clan));
        }

        if (group is not null)
        {
            foreach (string segment in group.Split('.'))
            {
                if (!CliffIdentifier.IsValidName(segment))
                {
                    throw new ArgumentException($"'{group}' is not a valid CLIFF group path.", nameof(group));
                }
            }
        }

        return new CliffScope(this, @namespace, clan, group);
    }

    /// <summary>
    ///     Adds a parsed document to the catalog.
    /// </summary>
    /// <param name="document">The document.</param>
    public void Add(CliffDocument document)
    {
        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }

        if (_documents.Contains(document))
        {
            return;
        }

        _documents.Add(document);
        Index(document);
    }

    /// <summary>
    ///     Parses and adds CLIFF text.
    /// </summary>
    /// <param name="text">The CLIFF text.</param>
    /// <param name="tolerant">Whether to apply Appendix C repairs.</param>
    public void Add(string text, bool tolerant = false)
    {
        if (text is null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        CliffDocument document = tolerant || _options.Tolerant
            ? Cliff.ParseTolerant(text)
            : Cliff.Parse(text);
        Add(document);
    }

    /// <summary>
    ///     Loads and adds a CLIFF file.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <param name="tolerant">Whether to apply Appendix C repairs.</param>
    public void AddFile(string path, bool tolerant = false)
    {
        CliffDocument document = Cliff.Load(
            path,
            new CliffParseOptions { Tolerant = tolerant || _options.Tolerant });
        Add(document);
    }

    /// <summary>
    ///     Loads every <c>.cliff</c> file under a directory, recursively.
    /// </summary>
    /// <param name="root">The localization root directory.</param>
    /// <param name="tolerant">Whether to apply Appendix C repairs.</param>
    public void AddDirectory(string root, bool tolerant = false)
    {
        if (root is null)
        {
            throw new ArgumentNullException(nameof(root));
        }

        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException("The localization directory '" + root + "' does not exist.");
        }

        foreach (string path in Directory.GetFiles(root, "*.cliff", SearchOption.AllDirectories))
        {
            AddFile(path, tolerant);
        }
    }

    /// <summary>
    ///     Returns the loaded documents with their serialized text.
    /// </summary>
    public IReadOnlyList<CliffFile> Files()
    {
        var files = new List<CliffFile>(_documents.Count);
        foreach (CliffDocument document in _documents)
        {
            files.Add(new CliffFile(
                document.Path,
                document.Header.Namespace,
                document.Header.Clan,
                document.Header.TargetLanguage,
                document.Header.SourceLanguage,
                Cliff.Serialize(document),
                document));
        }

        return files.AsReadOnly();
    }

    /// <summary>
    ///     Serializes the documents for a target language.
    /// </summary>
    /// <param name="locale">The target language. The active locale is the default.</param>
    /// <returns>One CLIFF document.</returns>
    public string ToCliff(string? locale = null)
    {
        string target = locale ?? Locale;
        var matches = _documents
            .Where(document =>
                string.Equals(document.Header.TargetLanguage, target, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count == 0)
        {
            throw new CliffI18nException($"No CLIFF document targets locale '{target}'.");
        }

        if (matches.Count == 1)
        {
            return Cliff.Serialize(matches[0]);
        }

        return Cliff.Serialize(MergeDocuments(matches, target));
    }

    /// <summary>
    ///     Resolves an entry ID input against the catalog.
    /// </summary>
    /// <param name="entryId">A canonical, colon, slash, clan, group or unique entry ID.</param>
    /// <param name="scope">The scope used for relative forms.</param>
    public CliffResolvedEntryId Resolve(string entryId, CliffScope? scope = null)
    {
        if (string.IsNullOrWhiteSpace(entryId))
        {
            Diagnose(CliffSeverity.Error, CliffI18nDiagnosticCodes.InvalidEntryId, "An entry ID cannot be empty.");
            throw new CliffI18nException("An entry ID cannot be empty.");
        }

        CliffResolvedEntryId resolved = ResolveCore(entryId.Trim(), scope);
        if (resolved.IsAmbiguous && _options.StrictEntryIds)
        {
            Diagnose(
                CliffSeverity.Error,
                CliffI18nDiagnosticCodes.AmbiguousKey,
                $"Entry ID '{entryId}' is ambiguous: {string.Join(", ", resolved.Candidates)}.",
                resolved.CanonicalId);
            throw new CliffAmbiguousEntryException(entryId, resolved.Candidates);
        }

        if (resolved.IsAmbiguous)
        {
            Diagnose(
                CliffSeverity.Warning,
                CliffI18nDiagnosticCodes.AmbiguousKey,
                $"Entry ID '{entryId}' is ambiguous; selected '{resolved.CanonicalId}'.",
                resolved.CanonicalId);
        }

        return resolved;
    }

    /// <summary>
    ///     Finds the record for a canonical ID and locale, applying fallback.
    /// </summary>
    /// <param name="resolved">A resolved entry ID.</param>
    public CliffMessageRecord? RecordFor(CliffResolvedEntryId resolved)
    {
        if (resolved is null)
        {
            throw new ArgumentNullException(nameof(resolved));
        }

        return FindRecord(resolved);
    }

    /// <summary>
    ///     Returns the accumulated diagnostics.
    /// </summary>
    public IReadOnlyList<CliffI18nDiagnostic> Diagnostics()
    {
        return _diagnostics.AsReadOnly();
    }

    /// <summary>
    ///     Formats a message with the active locale.
    /// </summary>
    /// <param name="message">An ICU MessageFormat 1 or 2 message.</param>
    /// <param name="parameters">The format parameters.</param>
    /// <param name="locale">The locale. The active locale is the default.</param>
    public string Format(
        string message,
        IReadOnlyDictionary<string, object?>? parameters = null,
        string? locale = null)
    {
        string target = locale ?? Locale;
        try
        {
            return IcuMessageFormat.Format(message, MergeParameters(parameters), CreateIcuOptions(target));
        }
        catch (IcuFormatException exception)
        {
            Diagnose(
                CliffSeverity.Error,
                CliffI18nDiagnosticCodes.FormatError,
                exception.Message,
                locale: target);
            return message;
        }
    }

    /// <summary>
    ///     Formats a message with explicit ICU options.
    /// </summary>
    /// <param name="message">An ICU MessageFormat 1 or 2 message.</param>
    /// <param name="parameters">The format parameters.</param>
    /// <param name="options">The ICU options.</param>
    public string Format(
        string message,
        IReadOnlyDictionary<string, object?>? parameters,
        IcuFormatOptions options)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        try
        {
            return IcuMessageFormat.Format(message, MergeParameters(parameters), options);
        }
        catch (IcuFormatException exception)
        {
            Diagnose(
                CliffSeverity.Error,
                CliffI18nDiagnosticCodes.FormatError,
                exception.Message,
                locale: options.Locale);
            return message;
        }
    }

    /// <summary>
    ///     Formats a message as parts with the active locale.
    /// </summary>
    /// <param name="message">An ICU MessageFormat 1 or 2 message.</param>
    /// <param name="parameters">The format parameters.</param>
    /// <param name="locale">The locale. The active locale is the default.</param>
    public IReadOnlyList<MessagePart> FormatToParts(
        string message,
        IReadOnlyDictionary<string, object?>? parameters = null,
        string? locale = null)
    {
        string target = locale ?? Locale;
        try
        {
            return IcuMessageFormat.FormatToParts(message, MergeParameters(parameters), CreateIcuOptions(target));
        }
        catch (IcuFormatException exception)
        {
            Diagnose(
                CliffSeverity.Error,
                CliffI18nDiagnosticCodes.FormatError,
                exception.Message,
                locale: target);
            return [new MessagePart(MessagePartKind.Literal, message)];
        }
    }

    /// <summary>
    ///     Formats a message as parts with explicit ICU options.
    /// </summary>
    /// <param name="message">An ICU MessageFormat 1 or 2 message.</param>
    /// <param name="parameters">The format parameters.</param>
    /// <param name="options">The ICU options.</param>
    public IReadOnlyList<MessagePart> FormatToParts(
        string message,
        IReadOnlyDictionary<string, object?>? parameters,
        IcuFormatOptions options)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        try
        {
            return IcuMessageFormat.FormatToParts(message, MergeParameters(parameters), options);
        }
        catch (IcuFormatException exception)
        {
            Diagnose(
                CliffSeverity.Error,
                CliffI18nDiagnosticCodes.FormatError,
                exception.Message,
                locale: options.Locale);
            return [new MessagePart(MessagePartKind.Literal, message)];
        }
    }

    /// <summary>
    ///     Selects catalog entries.
    /// </summary>
    /// <param name="query">The query.</param>
    public IReadOnlyList<CliffMessageRecord> Query(CliffEntryQuery query)
    {
        if (query is null)
        {
            throw new ArgumentNullException(nameof(query));
        }

        bool allLocales = string.Equals(query.Locale, "all", StringComparison.OrdinalIgnoreCase);
        var results = new List<CliffMessageRecord>();
        foreach (CliffMessageRecord record in _records)
        {
            if (query.Namespace is not null && !Same(record.Namespace, query.Namespace))
            {
                continue;
            }

            if (query.Clan is not null && !Same(record.Clan, query.Clan))
            {
                continue;
            }

            if (query.Group is not null && !IsGroupMatch(record.Group, query.Group))
            {
                continue;
            }

            if (!allLocales && !Same(record.Locale, query.Locale))
            {
                continue;
            }

            string status = record.Entry.Status ?? CliffStatus.Initial;
            if (query.Statuses.Count > 0 && !query.Statuses.Any(item => Same(item, status)))
            {
                continue;
            }

            bool hasTarget = !(record.Document.SpecVersion == CliffVersion.V1_2 ? record.Entry.Target is null : string.IsNullOrEmpty(record.Entry.Target));
            if (query.Target == CliffTargetPresence.Present && !hasTarget)
            {
                continue;
            }

            if (query.Target == CliffTargetPresence.Missing && hasTarget)
            {
                continue;
            }

            results.Add(record);
        }

        return results.AsReadOnly();
    }

    /// <summary>
    ///     Returns entries without a target or in the <c>initial</c> state.
    /// </summary>
    /// <param name="scope">An optional scope filter.</param>
    public IReadOnlyList<CliffMessageRecord> Untranslated(CliffScope? scope = null)
    {
        var results = new List<CliffMessageRecord>();
        foreach (CliffMessageRecord record in _records)
        {
            if (!InScope(record, scope) || !Same(record.Locale, Locale))
            {
                continue;
            }

            string status = record.Entry.Status ?? CliffStatus.Initial;
            if (Same(status, CliffStatus.Initial) || (record.Document.SpecVersion == CliffVersion.V1_2 ? record.Entry.Target is null : string.IsNullOrEmpty(record.Entry.Target)))
            {
                results.Add(record);
            }
        }

        return results.AsReadOnly();
    }

    /// <summary>
    ///     Returns entries in a status.
    /// </summary>
    /// <param name="status">The status tag.</param>
    /// <param name="scope">An optional scope filter.</param>
    public IReadOnlyList<CliffMessageRecord> ByStatus(string status, CliffScope? scope = null)
    {
        var query = new CliffEntryQuery { Locale = Locale };
        query.Statuses.Add(status);
        return Query(query).Where(record => InScope(record, scope)).ToList().AsReadOnly();
    }

    /// <summary>
    ///     Counts entries by status for the active locale.
    /// </summary>
    /// <param name="scope">An optional scope filter.</param>
    public CliffStatusCounts StatusCounts(CliffScope? scope = null)
    {
        var counts = new CliffStatusCounts();
        foreach (CliffMessageRecord record in _records)
        {
            if (!InScope(record, scope) || !Same(record.Locale, Locale))
            {
                continue;
            }

            counts.Add(record.Entry.Status);
        }

        return counts;
    }

    /// <summary>
    ///     Returns the canonical IDs that belong to a scope.
    /// </summary>
    /// <param name="scope">The scope.</param>
    public IReadOnlyList<string> EntryIds(CliffScope scope)
    {
        if (scope is null)
        {
            throw new ArgumentNullException(nameof(scope));
        }

        var ids = new List<string>();
        foreach (CliffMessageRecord record in _records)
        {
            if (InScope(record, scope) && !ids.Contains(record.CanonicalId))
            {
                ids.Add(record.CanonicalId);
            }
        }

        return ids.AsReadOnly();
    }

    internal CliffMessageRecord? FindRecord(CliffResolvedEntryId resolved)
    {
        if (!_byCanonical.TryGetValue(resolved.CanonicalId, out List<CliffMessageRecord>? records))
        {
            return null;
        }

        CliffMessageRecord? exact = records.FirstOrDefault(record => Same(record.Locale, Locale));
        if (exact is not null)
        {
            return exact;
        }

        if (_options.FallbackLocale is not null)
        {
            CliffMessageRecord? fallback =
                records.FirstOrDefault(record => Same(record.Locale, _options.FallbackLocale));
            if (fallback is not null)
            {
                ReportFallback(resolved.CanonicalId, _options.FallbackLocale, "fallback locale");
                return fallback;
            }
        }

        CliffMessageRecord? source = records.FirstOrDefault(record => Same(record.Locale, record.SourceLanguage));
        source ??= records.FirstOrDefault();
        if (source is not null && !Same(source.Locale, Locale))
        {
            ReportFallback(resolved.CanonicalId, source.Locale, "source language");
        }

        return source;
    }

    internal object Render(
        CliffMessageBuilder builder,
        IReadOnlyDictionary<string, object?>? parameters,
        bool parts)
    {
        CliffResolvedEntryId resolved = builder.Resolve();
        CliffMessageRecord? record = FindRecord(resolved);
        if (record is null)
        {
            string missing = MissingText(builder, resolved);
            return parts
                ? new[] { new MessagePart(MessagePartKind.Literal, missing) }
                : missing;
        }

        CliffEntry entry = record.Entry;
        bool hasTarget = record.Document.SpecVersion == CliffVersion.V1_2 ? entry.Target is not null : !string.IsNullOrEmpty(entry.Target);
        string template = hasTarget ? entry.Target! : entry.Source;
        string locale = hasTarget ? record.Locale : record.SourceLanguage;
        if (!hasTarget && !Same(record.Locale, record.SourceLanguage))
        {
            Diagnose(
                CliffSeverity.Info,
                CliffI18nDiagnosticCodes.SourceFallback,
                $"Entry '{record.CanonicalId}' has no target for '{record.Locale}'; the source text was used.",
                record.CanonicalId,
                record.Locale,
                record.Namespace,
                record.Clan,
                record.Group);
        }

        IReadOnlyDictionary<string, object?> merged = MergeParameters(parameters);
        if (parts)
        {
            IReadOnlyList<MessagePart> result;
            try
            {
                result = IcuMessageFormat.FormatToParts(template, merged, CreateIcuOptions(locale, record));
            }
            catch (IcuFormatException exception)
            {
                DiagnoseFormatError(record, exception);
                return new[] { new MessagePart(MessagePartKind.Literal, template) };
            }

            if (_options.EnforceMaxWidth)
            {
                CheckWidth(record,
                    string.Concat(result.Where(part => part.Kind != MessagePartKind.Markup).Select(part => part.Value)),
                    locale);
            }

            return result;
        }

        string text;
        try
        {
            text = IcuMessageFormat.Format(template, merged, CreateIcuOptions(locale, record));
        }
        catch (IcuFormatException exception)
        {
            DiagnoseFormatError(record, exception);
            return template;
        }

        if (_options.EnforceMaxWidth)
        {
            CheckWidth(record, text, locale);
        }

        return text;
    }

    internal CliffMessageMetadata Metadata(CliffMessageBuilder builder)
    {
        CliffResolvedEntryId resolved = builder.Resolve();
        CliffMessageRecord? record = FindRecord(resolved);
        if (record is null)
        {
            return new CliffMessageMetadata(
                resolved.CanonicalId,
                resolved.Namespace,
                resolved.Clan,
                resolved.Group,
                resolved.Id,
                Locale,
                Locale,
                Locale,
                "standard",
                null,
                null,
                null,
                Array.Empty<string>(),
                null,
                null,
                null,
                Array.Empty<string>(),
                null,
                EmptyExtensions);
        }

        CliffEntry entry = record.Entry;
        var metadata = record.Document.Resolve(record.GroupRef, entry);
        return new CliffMessageMetadata(
            record.CanonicalId,
            record.Namespace,
            record.Clan,
            record.Group,
            record.Id,
            Locale,
            record.SourceLanguage,
            record.Locale,
            record.Variant,
            entry.Source,
            entry.Target,
            metadata.Type,
            metadata.Emotion,
            entry.Status,
            metadata.Context,
            metadata.MaxWidth,
            entry.References.ToList().AsReadOnly(),
            entry.Reviewer,
            new Dictionary<string, string>(entry.Extensions, StringComparer.Ordinal));
    }

    private void DiagnoseFormatError(CliffMessageRecord record, IcuFormatException exception)
    {
        Diagnose(
            CliffSeverity.Error,
            CliffI18nDiagnosticCodes.FormatError,
            exception.Message,
            record.CanonicalId,
            record.Locale,
            record.Namespace,
            record.Clan,
            record.Group);
    }

    private void CheckWidth(CliffMessageRecord record, string text, string locale)
    {
        int? maxWidth = record.Document.Resolve(record.GroupRef, record.Entry).MaxWidth;
        if (maxWidth is null)
        {
            return;
        }

        int cells;
        if (record.Document.SpecVersion == CliffVersion.V1_2)
        {
            if (record.Entry.Target is null)
            {
                return;
            }

            var width = Cliff.CheckRenderedWidth(maxWidth, [text]);
            if (width.Cells is null)
            {
                Diagnose(CliffSeverity.Warning, "width.incomplete", "Tab stops are required to measure the target.",
                    record.CanonicalId, locale, record.Namespace, record.Clan, record.Group);
                return;
            }
            cells = width.Cells.Value;
        }
        else
        {
            cells = CliffDisplayWidth.Cells(text);
        }

        if (cells <= maxWidth.Value)
        {
            return;
        }

        Diagnose(
            CliffSeverity.Warning,
            CliffI18nDiagnosticCodes.WidthExceeded,
            $"Rendered width {cells} exceeds max-width {maxWidth.Value} for '{record.CanonicalId}' in '{locale}'.",
            record.CanonicalId,
            locale,
            record.Namespace,
            record.Clan,
            record.Group);
    }

    private string MissingText(CliffMessageBuilder builder, CliffResolvedEntryId resolved)
    {
        Diagnose(
            CliffSeverity.Warning,
            CliffI18nDiagnosticCodes.MissingKey,
            $"Missing CLIFF entry '{resolved.CanonicalId}' for locale '{Locale}'.",
            resolved.CanonicalId,
            Locale,
            resolved.Namespace,
            resolved.Clan,
            resolved.Group);

        return _options.Missing switch
        {
            CliffMissingBehavior.Empty => string.Empty,
            CliffMissingBehavior.Source => SourceText(resolved.CanonicalId),
            CliffMissingBehavior.Throw => throw new CliffMissingEntryException(resolved.CanonicalId, Locale),
            _ => builder.EntryId
        };
    }

    private string SourceText(string canonicalId)
    {
        if (!_byCanonical.TryGetValue(canonicalId, out List<CliffMessageRecord>? records))
        {
            return string.Empty;
        }

        CliffMessageRecord? source = records.FirstOrDefault(record => Same(record.Locale, record.SourceLanguage));
        return source?.Entry.Source ?? string.Empty;
    }

    private CliffResolvedEntryId ResolveCore(string input, CliffScope? scope)
    {
        if (_options.Aliases.TryGetValue(input, out string? alias) &&
            !string.Equals(alias, input, StringComparison.Ordinal))
        {
            return ResolveCore(alias.Trim(), scope);
        }

        var candidates = new List<string>();
        AddCandidate(candidates, input);
        if (input.IndexOf(':') is int colon && colon > 0)
        {
            AddCandidate(candidates, input.Substring(0, colon) + "." + input.Substring(colon + 1).Replace('/', '.'));
        }

        if (input.IndexOf('/') >= 0)
        {
            AddCandidate(candidates, input.Replace('/', '.'));
        }

        if (scope is not null)
        {
            AddCandidate(candidates, scope.Namespace + "." + scope.Clan + "." + input);
            if (!string.IsNullOrEmpty(scope.Group))
            {
                AddCandidate(candidates, scope.Namespace + "." + scope.Clan + "." + scope.Group + "." + input);
            }

            AddCandidate(candidates, scope.Namespace + "." + input);
        }

        foreach (string candidate in candidates)
        {
            if (_byCanonical.ContainsKey(candidate))
            {
                return FromCanonical(candidate, true);
            }
        }

        string suffix = "." + input.Replace(':', '.').Replace('/', '.');
        var matches = _byCanonical.Keys
            .Where(canonical => canonical.EndsWith(suffix, StringComparison.Ordinal))
            .OrderBy(canonical => canonical, StringComparer.Ordinal)
            .ToList();
        if (matches.Count == 1)
        {
            return FromCanonical(matches[0], true);
        }

        if (matches.Count > 1)
        {
            return new CliffResolvedEntryId(
                NamespaceOf(matches[0]),
                ClanOf(matches[0]),
                GroupOf(matches[0]),
                IdOf(matches[0]),
                matches[0],
                true,
                true,
                matches.AsReadOnly());
        }

        string guessed = candidates.Count > 0 ? candidates[0] : input;
        return FromCanonical(guessed, false);
    }

    private static CliffResolvedEntryId FromCanonical(string canonical, bool exists)
    {
        string[] segments = canonical.Split('.');
        if (segments.Length >= 4)
        {
            return new CliffResolvedEntryId(
                segments[0],
                segments[1],
                string.Join(".", segments, 2, segments.Length - 3),
                segments[segments.Length - 1],
                canonical,
                exists,
                false,
                Array.Empty<string>());
        }

        return new CliffResolvedEntryId(
            segments.Length > 0 ? segments[0] : string.Empty,
            segments.Length > 1 ? segments[1] : string.Empty,
            segments.Length > 2 ? string.Join(".", segments, 2, segments.Length - 2) : string.Empty,
            segments.Length > 0 ? segments[segments.Length - 1] : string.Empty,
            canonical,
            exists,
            false,
            Array.Empty<string>());
    }

    private static string NamespaceOf(string canonical)
    {
        string[] segments = canonical.Split('.');
        return segments.Length > 0 ? segments[0] : string.Empty;
    }

    private static string ClanOf(string canonical)
    {
        string[] segments = canonical.Split('.');
        return segments.Length > 1 ? segments[1] : string.Empty;
    }

    private static string GroupOf(string canonical)
    {
        string[] segments = canonical.Split('.');
        return segments.Length > 3 ? string.Join(".", segments, 2, segments.Length - 3) : string.Empty;
    }

    private static string IdOf(string canonical)
    {
        string[] segments = canonical.Split('.');
        return segments.Length > 0 ? segments[segments.Length - 1] : string.Empty;
    }

    private static void AddCandidate(List<string> candidates, string candidate)
    {
        if (!string.IsNullOrEmpty(candidate) && !candidates.Contains(candidate))
        {
            candidates.Add(candidate);
        }
    }

    private void Index(CliffDocument document)
    {
        CliffHeader header = document.Header;
        foreach (CliffGroup group in document.Groups)
        {
            foreach (CliffEntry entry in group.Entries)
            {
                string canonical = header.Namespace + "." + header.Clan + "." + group.Path + "." + entry.Id;
                if (!_byCanonical.TryGetValue(canonical, out List<CliffMessageRecord>? records))
                {
                    records = [];
                    _byCanonical.Add(canonical, records);
                }

                if (records.Any(record => Same(record.Locale, header.TargetLanguage)))
                {
                    Diagnose(
                        CliffSeverity.Error,
                        CliffI18nDiagnosticCodes.DuplicateEntry,
                        $"Duplicate canonical ID '{canonical}' for locale '{header.TargetLanguage}'.",
                        canonical,
                        header.TargetLanguage,
                        header.Namespace,
                        header.Clan,
                        group.Path);
                    continue;
                }

                var record = new CliffMessageRecord(
                    canonical,
                    header.Namespace,
                    header.Clan,
                    group.Path,
                    entry.Id,
                    header.TargetLanguage,
                    header.SourceLanguage,
                    header.VariantTag,
                    document,
                    group,
                    entry);
                records.Add(record);
                _records.Add(record);
            }
        }
    }

    private CliffDocument MergeDocuments(List<CliffDocument> documents, string locale)
    {
        CliffDocument first = documents[0];
        foreach (CliffDocument document in documents)
        {
            if (!Same(document.Header.Namespace, first.Header.Namespace) ||
                !Same(document.Header.Clan, first.Header.Clan))
            {
                throw new CliffI18nException(
                    $"Cannot merge CLIFF documents for locale '{locale}' with different namespace or clan.");
            }
        }

        var merged = new CliffDocument
        {
            SpecVersion = first.SpecVersion
        };
        CopyHeader(first.Header, merged.Header);
        var groups = new Dictionary<string, CliffGroup>(StringComparer.Ordinal);
        foreach (CliffDocument document in documents)
        {
            foreach (CliffGroup group in document.Groups)
            {
                if (!groups.TryGetValue(group.Path, out CliffGroup? target))
                {
                    target = CliffDocumentCloner.CloneGroup(group, false);
                    groups.Add(group.Path, target);
                    merged.Groups.Add(target);
                }

                foreach (CliffEntry entry in group.Entries)
                {
                    if (target.Entries.Any(existing => Same(existing.Id, entry.Id)))
                    {
                        Diagnose(
                            CliffSeverity.Error,
                            CliffI18nDiagnosticCodes.DuplicateEntry,
                            $"Duplicate entry '{entry.Id}' in group '[{group.Path}]' for locale '{locale}'.",
                            entry.Id,
                            locale,
                            merged.Header.Namespace,
                            merged.Header.Clan,
                            group.Path);
                        continue;
                    }

                    target.Entries.Add(entry);
                }
            }
        }

        return merged;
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

    private IcuFormatOptions CreateIcuOptions(string locale, CliffMessageRecord? record = null)
    {
        return new IcuFormatOptions
        {
            Locale = locale,
            Dialect = record?.Document.Resolve(record.GroupRef, record.Entry).Format switch
            {
                "plain" => IcuDialect.Plain,
                "mf1" => IcuDialect.MessageFormat1,
                "mf2" => IcuDialect.MessageFormat2,
                _ => null
            },
            BidiIsolation = _options.BidiIsolation,
            Functions = _options.IcuFunctions ?? _defaultFunctions
        };
    }

    private IReadOnlyDictionary<string, object?> MergeParameters(IReadOnlyDictionary<string, object?>? parameters)
    {
        if (_options.DefaultParameters is null && parameters is null)
        {
            return EmptyParameters;
        }

        var merged = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (_options.DefaultParameters is not null)
        {
            foreach (KeyValuePair<string, object?> pair in _options.DefaultParameters)
            {
                merged[pair.Key] = pair.Value;
            }
        }

        if (parameters is not null)
        {
            foreach (KeyValuePair<string, object?> pair in parameters)
            {
                merged[pair.Key] = pair.Value;
            }
        }

        return merged;
    }

    private static bool InScope(CliffMessageRecord record, CliffScope? scope)
    {
        if (scope is null)
        {
            return true;
        }

        return Same(record.Namespace, scope.Namespace) &&
               Same(record.Clan, scope.Clan) &&
               (string.IsNullOrEmpty(scope.Group) || IsGroupMatch(record.Group, scope.Group!));
    }

    private static bool IsGroupMatch(string group, string filter)
    {
        return Same(group, filter) ||
               group.StartsWith(filter + ".", StringComparison.Ordinal);
    }

    private void ReportFallback(string canonicalId, string? locale, string reason)
    {
        string key = canonicalId + "|" + Locale + "|" + locale;
        if (!_reportedFallbacks.Add(key))
        {
            return;
        }

        Diagnose(
            CliffSeverity.Info,
            CliffI18nDiagnosticCodes.FallbackUsed,
            $"Entry '{canonicalId}' fell back to '{locale}' ({reason}) for '{Locale}'.",
            canonicalId,
            Locale);
    }

    private void Diagnose(
        CliffSeverity severity,
        string code,
        string message,
        string? entryId = null,
        string? locale = null,
        string? @namespace = null,
        string? clan = null,
        string? group = null)
    {
        var diagnostic = new CliffI18nDiagnostic(severity, code, message, entryId, locale, @namespace, clan, group);
        _diagnostics.Add(diagnostic);
        _options.OnDiagnostic?.Invoke(diagnostic);
    }

    private static bool Same(string? left, string? right)
    {
        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static string RequireLanguageTag(string locale, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(locale))
        {
            throw new ArgumentException("A locale cannot be empty.", parameterName);
        }

        try
        {
            _ = CultureInfo.GetCultureInfo(locale);
        }
        catch (CultureNotFoundException exception)
        {
            throw new ArgumentException($"'{locale}' is not a known culture.", parameterName, exception);
        }

        return locale;
    }
}

internal static class CliffStatus
{
    public const string Initial = "initial";
    public const string Translated = "translated";
    public const string Reviewed = "reviewed";
    public const string Final = "final";

    public static bool IsKnown(string? status)
    {
        return status is Initial or Translated or Reviewed or Final;
    }

    public static string Reconcile(
        CliffEntry entry,
        string? previousSource,
        string? previousTarget,
        string? explicitStatus,
        string? previousStatus, bool preserveEmpty)
    {
        if (explicitStatus is not null)
        {
            return explicitStatus;
        }

        if (preserveEmpty ? entry.Target is null : string.IsNullOrEmpty(entry.Target))
        {
            return Initial;
        }

        if (preserveEmpty ? previousTarget is null : string.IsNullOrEmpty(previousTarget))
        {
            return Translated;
        }

        if (!string.Equals(previousSource, entry.Source, StringComparison.Ordinal))
        {
            return Translated;
        }

        if (previousStatus is Reviewed or Final)
        {
            return Translated;
        }

        return IsKnown(previousStatus) ? previousStatus! : Translated;
    }
}
