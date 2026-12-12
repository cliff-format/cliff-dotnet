using System.Globalization;

namespace CliffFormat.I18n;

/// <summary>
///     Builds one CLIFF document for a target language and merges it into an
///     existing file without overwriting reviewed or final entries.
/// </summary>
public sealed class CliffCatalogBuilder
{
    private readonly Dictionary<string, CliffGroupBuilder> _groups = new(StringComparer.Ordinal);

    /// <summary>
    ///     Initializes a new builder.
    /// </summary>
    /// <param name="namespace">The document namespace.</param>
    /// <param name="clan">The document clan.</param>
    /// <param name="sourceLanguage">The source language. The default is <c>en-US</c>.</param>
    /// <param name="targetLanguage">The target language. The source language is the default.</param>
    public CliffCatalogBuilder(
        string @namespace,
        string clan,
        string sourceLanguage = "en-US",
        string? targetLanguage = null)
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

        Document.SpecVersion = CliffVersion.Current;
        Document.Header.Namespace = @namespace;
        Document.Header.Clan = clan;
        Document.Header.SourceLanguage = RequireCulture(sourceLanguage, nameof(sourceLanguage));
        Document.Header.TargetLanguage = RequireCulture(targetLanguage ?? sourceLanguage, nameof(targetLanguage));
    }

    /// <summary>
    ///     Gets the document being built.
    /// </summary>
    public CliffDocument Document { get; } = new();

    /// <summary>
    ///     Sets the document title.
    /// </summary>
    /// <param name="title">The title.</param>
    public CliffCatalogBuilder Title(string? title)
    {
        Document.Header.Title = title;
        return this;
    }

    /// <summary>
    ///     Sets the document info field.
    /// </summary>
    /// <param name="info">The info text.</param>
    public CliffCatalogBuilder Info(string? info)
    {
        Document.Header.Info = info;
        return this;
    }

    /// <summary>
    ///     Sets the document standard field.
    /// </summary>
    /// <param name="standard">The standard text.</param>
    public CliffCatalogBuilder Standard(string? standard)
    {
        Document.Header.Standard = standard;
        return this;
    }

    /// <summary>
    ///     Sets the document variant.
    /// </summary>
    /// <param name="variant">The variant tag.</param>
    public CliffCatalogBuilder Variant(CliffVariant variant)
    {
        Document.Header.VariantTag = variant == CliffVariant.Glossary ? "glossary" : "standard";
        return this;
    }

    /// <summary>
    ///     Adds a dependency path.
    /// </summary>
    /// <param name="path">The relative dependency path.</param>
    public CliffCatalogBuilder Dependency(string path)
    {
        if (path is null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        Document.Header.Dependencies.Add(path);
        return this;
    }

    /// <summary>
    ///     Sets an <c>x-</c> header extension.
    /// </summary>
    /// <param name="name">The extension name; it must start with <c>x-</c>.</param>
    /// <param name="value">The extension value.</param>
    public CliffCatalogBuilder Extension(string name, string value)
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

        Document.Header.Extensions[name] = value;
        return this;
    }

    /// <summary>
    ///     Creates or returns a group.
    /// </summary>
    /// <param name="path">The group path.</param>
    public CliffGroupBuilder Group(string path)
    {
        if (path is null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        if (_groups.TryGetValue(path, out CliffGroupBuilder? existing))
        {
            return existing;
        }

        foreach (string segment in path.Split('.'))
        {
            if (!CliffIdentifier.IsValidName(segment))
            {
                throw new ArgumentException($"'{path}' is not a valid CLIFF group path.", nameof(path));
            }
        }

        var group = new CliffGroup { Path = path };
        Document.Groups.Add(group);
        var builder = new CliffGroupBuilder(this, group);
        _groups.Add(path, builder);
        return builder;
    }

    /// <summary>
    ///     Creates or returns a group and configures it.
    /// </summary>
    /// <param name="path">The group path.</param>
    /// <param name="configure">The group configuration.</param>
    public CliffCatalogBuilder Group(string path, Action<CliffGroupBuilder> configure)
    {
        if (configure is null)
        {
            throw new ArgumentNullException(nameof(configure));
        }

        configure(Group(path));
        return this;
    }

    /// <summary>
    ///     Returns the built document.
    /// </summary>
    public CliffDocument Build()
    {
        return Document;
    }

    /// <summary>
    ///     Returns the built document after validation.
    /// </summary>
    /// <exception cref="CliffI18nException">The document has validation errors.</exception>
    public CliffDocument BuildValidated()
    {
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(Document);
        if (diagnostics.HasErrors())
        {
            throw new CliffI18nException(
                "The catalog has validation errors: " +
                string.Join("; ",
                    diagnostics.Where(item => item.Severity == CliffSeverity.Error).Select(item => item.Message)));
        }

        return Document;
    }

    /// <summary>
    ///     Merges this document into an existing document.
    /// </summary>
    /// <param name="existing">The existing document.</param>
    /// <param name="options">The merge options.</param>
    public CliffCatalogMergeResult MergeInto(CliffDocument existing, CliffCatalogMergeOptions? options = null)
    {
        if (existing is null)
        {
            throw new ArgumentNullException(nameof(existing));
        }

        return CliffCatalogFile.Merge(existing, Document, options);
    }

    /// <summary>
    ///     Writes the document under <c>&lt;root&gt;/&lt;target-language&gt;/&lt;clan&gt;.cliff</c>,
    ///     merging into an existing file when one exists.
    /// </summary>
    /// <param name="root">The localization root directory.</param>
    /// <param name="options">The merge options.</param>
    public CliffCatalogMergeResult WriteTo(string root, CliffCatalogMergeOptions? options = null)
    {
        return CliffCatalogFile.Write(root, Document, options);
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
}
