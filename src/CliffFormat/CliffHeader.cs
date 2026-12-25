using System.Collections.ObjectModel;

namespace CliffFormat;

/// <summary>
///     Holds the family-level fields of a CLIFF document.
/// </summary>
public sealed class CliffHeader
{
    /// <summary>Gets or sets the local message format.</summary>
    public string? Format { get; set; }

    /// <summary>Gets local field operations (assign, replace or clear).</summary>
    public IDictionary<string, string> Operations { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    ///     Gets or sets the namespace segment of every canonical ID.
    /// </summary>
    public string Namespace { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the clan segment; one file describes one clan.
    /// </summary>
    public string Clan { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the source language as a BCP 47 tag.
    /// </summary>
    public string SourceLanguage { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the target language as a BCP 47 tag.
    /// </summary>
    public string TargetLanguage { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the project or source-content version, not the CLIFF version.
    /// </summary>
    public string? Version { get; set; }

    /// <summary>
    ///     Gets or sets the raw <c>variant</c> tag, which the validator checks against
    ///     its closed vocabulary.
    /// </summary>
    public string VariantTag { get; set; } = "standard";

    /// <summary>
    ///     Gets the typed file variant derived from <see cref="VariantTag" />.
    /// </summary>
    public CliffVariant Variant => string.Equals(VariantTag, "glossary", StringComparison.Ordinal)
        ? CliffVariant.Glossary
        : CliffVariant.Standard;

    /// <summary>
    ///     Gets or sets the short human-readable family description.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    ///     Gets or sets the family-level context prose.
    /// </summary>
    public string? Info { get; set; }

    /// <summary>
    ///     Gets or sets the family-level translation standards or policies.
    /// </summary>
    public string? Standard { get; set; }

    /// <summary>
    ///     Gets the relative paths of prerequisite files.
    /// </summary>
    public Collection<string> Dependencies { get; } = [];

    /// <summary>
    ///     Gets the raw <c>x-</c> extension values keyed by field name. A value is
    ///     the CLIFF field text as written, including the quotes of a string value.
    ///     The serializer preserves a valid raw value and quotes one that is not.
    /// </summary>
    public IDictionary<string, string> Extensions { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    ///     Gets the one-based source line of each header field, keyed by field name.
    /// </summary>
    internal IDictionary<string, int> Lines { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
}
