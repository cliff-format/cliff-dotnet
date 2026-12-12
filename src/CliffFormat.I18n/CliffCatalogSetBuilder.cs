using System.Globalization;

namespace CliffFormat.I18n;

/// <summary>
///     Builds the source document and every target-language document for one
///     namespace and clan, so entries are authored once.
/// </summary>
public sealed class CliffCatalogSetBuilder
{
    private readonly string _clan;
    private readonly List<string> _dependencies = [];
    private readonly Dictionary<string, string> _extensions = new(StringComparer.Ordinal);
    private readonly List<GroupDefinition> _groupOrder = [];
    private readonly Dictionary<string, GroupDefinition> _groups = new(StringComparer.Ordinal);
    private readonly string _namespace;
    private readonly string _sourceLanguage;
    private readonly SortedSet<string> _targetLanguages = new(StringComparer.OrdinalIgnoreCase);
    private string? _info;
    private string? _standard;
    private string? _title;
    private CliffVariant _variant = CliffVariant.Standard;

    /// <summary>
    ///     Initializes a new set builder.
    /// </summary>
    /// <param name="namespace">The document namespace.</param>
    /// <param name="clan">The document clan.</param>
    /// <param name="sourceLanguage">The source language. The default is <c>en-US</c>.</param>
    public CliffCatalogSetBuilder(string @namespace, string clan, string sourceLanguage = "en-US")
    {
        if (@namespace is null)
        {
            throw new ArgumentNullException(nameof(@namespace));
        }

        if (clan is null)
        {
            throw new ArgumentNullException(nameof(clan));
        }

        if (!CliffIdentifier.IsValidName(@namespace))
        {
            throw new ArgumentException($"'{@namespace}' is not a valid CLIFF namespace.", nameof(@namespace));
        }

        if (!CliffIdentifier.IsValidName(clan))
        {
            throw new ArgumentException($"'{clan}' is not a valid CLIFF clan.", nameof(clan));
        }

        _namespace = @namespace;
        _clan = clan;
        _sourceLanguage = RequireCulture(sourceLanguage, nameof(sourceLanguage));
    }

    /// <summary>
    ///     Sets the document title.
    /// </summary>
    /// <param name="title">The title.</param>
    public CliffCatalogSetBuilder Title(string? title)
    {
        _title = title;
        return this;
    }

    /// <summary>
    ///     Sets the document info field.
    /// </summary>
    /// <param name="info">The info text.</param>
    public CliffCatalogSetBuilder Info(string? info)
    {
        _info = info;
        return this;
    }

    /// <summary>
    ///     Sets the document standard field.
    /// </summary>
    /// <param name="standard">The standard text.</param>
    public CliffCatalogSetBuilder Standard(string? standard)
    {
        _standard = standard;
        return this;
    }

    /// <summary>
    ///     Sets the document variant.
    /// </summary>
    /// <param name="variant">The variant.</param>
    public CliffCatalogSetBuilder Variant(CliffVariant variant)
    {
        _variant = variant;
        return this;
    }

    /// <summary>
    ///     Adds a dependency path to every document.
    /// </summary>
    /// <param name="path">The relative dependency path.</param>
    public CliffCatalogSetBuilder Dependency(string path)
    {
        if (path is null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        _dependencies.Add(path);
        return this;
    }

    /// <summary>
    ///     Sets an <c>x-</c> header extension on every document.
    /// </summary>
    /// <param name="name">The extension name; it must start with <c>x-</c>.</param>
    /// <param name="value">The extension value.</param>
    public CliffCatalogSetBuilder Extension(string name, string value)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }

        if (!name.StartsWith("x-", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Extension name '{name}' must start with 'x-'.", nameof(name));
        }

        _extensions[name] = value;
        return this;
    }

    /// <summary>
    ///     Declares a target language. It is added automatically when an entry sets
    ///     a target for it.
    /// </summary>
    /// <param name="language">A BCP 47 language tag.</param>
    public CliffCatalogSetBuilder TargetLanguage(string language)
    {
        _targetLanguages.Add(RequireCulture(language, nameof(language)));
        return this;
    }

    /// <summary>
    ///     Creates or returns a group.
    /// </summary>
    /// <param name="path">The group path.</param>
    public CliffCatalogSetGroupBuilder Group(string path)
    {
        if (path is null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        if (_groups.TryGetValue(path, out GroupDefinition? existing))
        {
            return new CliffCatalogSetGroupBuilder(this, existing);
        }

        foreach (string segment in path.Split('.'))
        {
            if (!CliffIdentifier.IsValidName(segment))
            {
                throw new ArgumentException($"'{path}' is not a valid CLIFF group path.", nameof(path));
            }
        }

        var group = new GroupDefinition(path);
        _groups.Add(path, group);
        _groupOrder.Add(group);
        return new CliffCatalogSetGroupBuilder(this, group);
    }

    /// <summary>
    ///     Creates or returns a group and configures it.
    /// </summary>
    /// <param name="path">The group path.</param>
    /// <param name="configure">The group configuration.</param>
    public CliffCatalogSetBuilder Group(string path, Action<CliffCatalogSetGroupBuilder> configure)
    {
        if (configure is null)
        {
            throw new ArgumentNullException(nameof(configure));
        }

        configure(Group(path));
        return this;
    }

    /// <summary>
    ///     Declares target languages in one call.
    /// </summary>
    /// <param name="languages">The BCP 47 language tags.</param>
    public CliffCatalogSetBuilder Targets(params string[] languages)
    {
        if (languages is null)
        {
            throw new ArgumentNullException(nameof(languages));
        }

        foreach (string language in languages)
        {
            TargetLanguage(language);
        }

        return this;
    }

    /// <summary>
    ///     Creates an entry with source text in one call.
    /// </summary>
    /// <param name="groupPath">The group path.</param>
    /// <param name="id">The entry ID.</param>
    /// <param name="source">The source text.</param>
    public CliffCatalogSetBuilder Entry(string groupPath, string id, string source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        Group(groupPath).Entry(id).Source(source);
        return this;
    }

    /// <summary>
    ///     Creates and configures an entry in one call.
    /// </summary>
    /// <param name="groupPath">The group path.</param>
    /// <param name="id">The entry ID.</param>
    /// <param name="configure">The entry configuration.</param>
    public CliffCatalogSetBuilder Entry(
        string groupPath,
        string id,
        Action<CliffCatalogSetEntryBuilder> configure)
    {
        if (configure is null)
        {
            throw new ArgumentNullException(nameof(configure));
        }

        configure(Group(groupPath).Entry(id));
        return this;
    }

    /// <summary>
    ///     Builds one document per language, starting with the source language.
    /// </summary>
    public IReadOnlyList<CliffDocument> BuildDocuments()
    {
        var documents = new List<CliffDocument> { BuildDocument(_sourceLanguage) };
        foreach (string language in _targetLanguages)
        {
            if (!string.Equals(language, _sourceLanguage, StringComparison.OrdinalIgnoreCase))
            {
                documents.Add(BuildDocument(language));
            }
        }

        return documents.AsReadOnly();
    }

    /// <summary>
    ///     Builds the document for one target language.
    /// </summary>
    /// <param name="targetLanguage">The target language.</param>
    public CliffDocument BuildDocument(string targetLanguage)
    {
        var document = new CliffDocument { SpecVersion = CliffVersion.Current };
        document.Header.Namespace = _namespace;
        document.Header.Clan = _clan;
        document.Header.SourceLanguage = _sourceLanguage;
        document.Header.TargetLanguage = RequireCulture(targetLanguage, nameof(targetLanguage));
        document.Header.Title = _title;
        document.Header.Info = _info;
        document.Header.Standard = _standard;
        document.Header.VariantTag = _variant == CliffVariant.Glossary ? "glossary" : "standard";
        foreach (string dependency in _dependencies)
        {
            document.Header.Dependencies.Add(dependency);
        }

        foreach (KeyValuePair<string, string> extension in _extensions)
        {
            document.Header.Extensions[extension.Key] = extension.Value;
        }

        bool isSource = string.Equals(targetLanguage, _sourceLanguage, StringComparison.OrdinalIgnoreCase);
        foreach (GroupDefinition definition in _groupOrder)
        {
            var group = new CliffGroup
            {
                Path = definition.Path,
                Type = definition.Type,
                Context = definition.Context,
                MaxWidth = definition.MaxWidth
            };
            foreach (string emotion in definition.Emotions)
            {
                group.Emotions.Add(emotion);
            }

            foreach (KeyValuePair<string, string> extension in definition.Extensions)
            {
                group.Extensions[extension.Key] = extension.Value;
            }

            foreach (EntryDefinition entryDefinition in definition.Entries)
            {
                string? target = null;
                if (!isSource)
                {
                    entryDefinition.Targets.TryGetValue(targetLanguage, out target);
                }

                var entry = new CliffEntry
                {
                    Id = entryDefinition.Id,
                    Source = entryDefinition.Source,
                    Target = target,
                    Type = entryDefinition.Type,
                    Context = entryDefinition.Context,
                    MaxWidth = entryDefinition.MaxWidth,
                    Reviewer = entryDefinition.Reviewer,
                    Status = target is null ? "initial" : "translated"
                };
                foreach (string emotion in entryDefinition.Emotions)
                {
                    entry.Emotions.Add(emotion);
                }

                foreach (string reference in entryDefinition.References)
                {
                    entry.References.Add(reference);
                }

                foreach (KeyValuePair<string, string> extension in entryDefinition.Extensions)
                {
                    entry.Extensions[extension.Key] = extension.Value;
                }

                group.Entries.Add(entry);
            }

            document.Groups.Add(group);
        }

        return document;
    }

    /// <summary>
    ///     Writes every document under <c>&lt;root&gt;/&lt;language&gt;/&lt;clan&gt;.cliff</c>.
    /// </summary>
    /// <param name="root">The localization root directory.</param>
    /// <param name="options">The merge options.</param>
    public IReadOnlyList<CliffCatalogMergeResult> WriteTo(string root, CliffCatalogMergeOptions? options = null)
    {
        var results = new List<CliffCatalogMergeResult>();
        foreach (CliffDocument document in BuildDocuments())
        {
            results.Add(CliffCatalogFile.Write(root, document, options));
        }

        return results.AsReadOnly();
    }

    internal void AddTargetLanguage(string language)
    {
        _targetLanguages.Add(RequireCulture(language, nameof(language)));
    }

    private static string RequireCulture(string culture, string parameterName)
    {
        if (culture is null)
        {
            throw new ArgumentNullException(parameterName);
        }

        if (string.IsNullOrWhiteSpace(culture))
        {
            throw new ArgumentException("A language tag cannot be empty.", parameterName);
        }

        try
        {
            _ = CultureInfo.GetCultureInfo(culture);
        }
        catch (CultureNotFoundException exception)
        {
            throw new ArgumentException($"'{culture}' is not a known culture.", parameterName, exception);
        }

        return culture;
    }

    internal sealed class GroupDefinition(string path)
    {
        public string Path { get; } = path;

        public string? Type { get; set; }

        public List<string> Emotions { get; } = [];

        public string? Context { get; set; }

        public int? MaxWidth { get; set; }

        public Dictionary<string, string> Extensions { get; } = new(StringComparer.Ordinal);

        public List<EntryDefinition> Entries { get; } = [];

        public EntryDefinition GetEntry(string id)
        {
            EntryDefinition? existing =
                Entries.FirstOrDefault(entry => string.Equals(entry.Id, id, StringComparison.Ordinal));
            if (existing is null)
            {
                existing = new EntryDefinition(id);
                Entries.Add(existing);
            }

            return existing;
        }
    }

    internal sealed class EntryDefinition(string id)
    {
        public string Id { get; } = id;

        public string Source { get; set; } = string.Empty;

        public string? Type { get; set; }

        public List<string> Emotions { get; } = [];

        public string? Context { get; set; }

        public int? MaxWidth { get; set; }

        public List<string> References { get; } = [];

        public string? Reviewer { get; set; }

        public Dictionary<string, string> Extensions { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, string> Targets { get; } = new(StringComparer.OrdinalIgnoreCase);
    }
}

/// <summary>
///     Configures one group in a <see cref="CliffCatalogSetBuilder" />.
/// </summary>
public sealed class CliffCatalogSetGroupBuilder
{
    private readonly CliffCatalogSetBuilder _catalog;
    private readonly CliffCatalogSetBuilder.GroupDefinition _group;

    internal CliffCatalogSetGroupBuilder(CliffCatalogSetBuilder catalog, CliffCatalogSetBuilder.GroupDefinition group)
    {
        _catalog = catalog;
        _group = group;
    }

    /// <summary>
    ///     Sets the inherited entry type.
    /// </summary>
    /// <param name="type">A CLIFF type tag.</param>
    public CliffCatalogSetGroupBuilder Type(string? type)
    {
        _group.Type = type;
        return this;
    }

    /// <summary>
    ///     Adds inherited emotions.
    /// </summary>
    /// <param name="emotions">The emotion tags.</param>
    public CliffCatalogSetGroupBuilder Emotion(params string[] emotions)
    {
        if (emotions is null)
        {
            throw new ArgumentNullException(nameof(emotions));
        }

        foreach (string emotion in emotions)
        {
            _group.Emotions.Add(emotion);
        }

        return this;
    }

    /// <summary>
    ///     Sets the inherited context.
    /// </summary>
    /// <param name="context">The context text.</param>
    public CliffCatalogSetGroupBuilder Context(string? context)
    {
        _group.Context = context;
        return this;
    }

    /// <summary>
    ///     Sets the inherited max-width.
    /// </summary>
    /// <param name="cells">The maximum width in cells.</param>
    public CliffCatalogSetGroupBuilder MaxWidth(int? cells)
    {
        _group.MaxWidth = cells;
        return this;
    }

    /// <summary>
    ///     Sets an <c>x-</c> extension field.
    /// </summary>
    /// <param name="name">The extension name; it must start with <c>x-</c>.</param>
    /// <param name="value">The extension value.</param>
    public CliffCatalogSetGroupBuilder Extension(string name, string value)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }

        if (!name.StartsWith("x-", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Extension name '{name}' must start with 'x-'.", nameof(name));
        }

        _group.Extensions[name] = value;
        return this;
    }

    /// <summary>
    ///     Creates or returns an entry.
    /// </summary>
    /// <param name="id">The entry ID.</param>
    public CliffCatalogSetEntryBuilder Entry(string id)
    {
        if (id is null)
        {
            throw new ArgumentNullException(nameof(id));
        }

        if (!CliffIdentifier.IsValidName(id))
        {
            throw new ArgumentException($"'{id}' is not a valid CLIFF entry ID.", nameof(id));
        }

        return new CliffCatalogSetEntryBuilder(_catalog, _group, _group.GetEntry(id));
    }

    /// <summary>
    ///     Returns the owning set builder.
    /// </summary>
    public CliffCatalogSetBuilder End()
    {
        return _catalog;
    }
}

/// <summary>
///     Configures one entry in a <see cref="CliffCatalogSetBuilder" />.
/// </summary>
public sealed class CliffCatalogSetEntryBuilder
{
    private readonly CliffCatalogSetBuilder _catalog;
    private readonly CliffCatalogSetBuilder.EntryDefinition _entry;
    private readonly CliffCatalogSetBuilder.GroupDefinition _group;

    internal CliffCatalogSetEntryBuilder(
        CliffCatalogSetBuilder catalog,
        CliffCatalogSetBuilder.GroupDefinition group,
        CliffCatalogSetBuilder.EntryDefinition entry)
    {
        _catalog = catalog;
        _group = group;
        _entry = entry;
    }

    /// <summary>
    ///     Sets the source text.
    /// </summary>
    /// <param name="source">The source text.</param>
    public CliffCatalogSetEntryBuilder Source(string source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        _entry.Source = source;
        return this;
    }

    /// <summary>
    ///     Sets a target text for one language.
    /// </summary>
    /// <param name="language">The BCP 47 language tag.</param>
    /// <param name="target">The target text.</param>
    public CliffCatalogSetEntryBuilder Target(string language, string target)
    {
        if (target is null)
        {
            throw new ArgumentNullException(nameof(target));
        }

        _catalog.AddTargetLanguage(language);
        _entry.Targets[language] = target;
        return this;
    }

    /// <summary>
    ///     Sets the entry type.
    /// </summary>
    /// <param name="type">A CLIFF type tag.</param>
    public CliffCatalogSetEntryBuilder Type(string? type)
    {
        _entry.Type = type;
        return this;
    }

    /// <summary>
    ///     Adds emotions.
    /// </summary>
    /// <param name="emotions">The emotion tags.</param>
    public CliffCatalogSetEntryBuilder Emotion(params string[] emotions)
    {
        if (emotions is null)
        {
            throw new ArgumentNullException(nameof(emotions));
        }

        foreach (string emotion in emotions)
        {
            _entry.Emotions.Add(emotion);
        }

        return this;
    }

    /// <summary>
    ///     Sets the translator context.
    /// </summary>
    /// <param name="context">The context text.</param>
    public CliffCatalogSetEntryBuilder Context(string? context)
    {
        _entry.Context = context;
        return this;
    }

    /// <summary>
    ///     Sets the display max-width.
    /// </summary>
    /// <param name="cells">The maximum width in cells.</param>
    public CliffCatalogSetEntryBuilder MaxWidth(int? cells)
    {
        _entry.MaxWidth = cells;
        return this;
    }

    /// <summary>
    ///     Adds references.
    /// </summary>
    /// <param name="paths">The reference paths or URLs.</param>
    public CliffCatalogSetEntryBuilder Reference(params string[] paths)
    {
        if (paths is null)
        {
            throw new ArgumentNullException(nameof(paths));
        }

        foreach (string path in paths)
        {
            _entry.References.Add(path);
        }

        return this;
    }

    /// <summary>
    ///     Sets the reviewer.
    /// </summary>
    /// <param name="reviewer">The reviewer name.</param>
    public CliffCatalogSetEntryBuilder Reviewer(string? reviewer)
    {
        _entry.Reviewer = reviewer;
        return this;
    }

    /// <summary>
    ///     Sets an <c>x-</c> extension field.
    /// </summary>
    /// <param name="name">The extension name; it must start with <c>x-</c>.</param>
    /// <param name="value">The extension value.</param>
    public CliffCatalogSetEntryBuilder Extension(string name, string value)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }

        if (!name.StartsWith("x-", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Extension name '{name}' must start with 'x-'.", nameof(name));
        }

        _entry.Extensions[name] = value;
        return this;
    }

    /// <summary>
    ///     Returns the owning group builder.
    /// </summary>
    public CliffCatalogSetGroupBuilder End()
    {
        return new CliffCatalogSetGroupBuilder(_catalog, _group);
    }
}
