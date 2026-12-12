namespace CliffFormat.Authoring;

/// <summary>
///     Marks a class as the root of a CLIFF catalog. Nested classes hold groups;
///     annotated <c>const string</c> fields hold messages.
/// </summary>
/// <remarks>
///     The class is a declaration only. A build tool scans it and writes CLIFF
///     documents; it is not read at run time.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class CliffCatalogAttribute : Attribute
{
    /// <summary>
    ///     Initializes a catalog declaration.
    /// </summary>
    /// <param name="namespace">The CLIFF namespace.</param>
    /// <param name="clan">The CLIFF clan. It also selects the generated file name.</param>
    /// <exception cref="ArgumentNullException">
    ///     <paramref name="namespace" /> or <paramref name="clan" /> is <see langword="null" />.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     <paramref name="namespace" /> or <paramref name="clan" /> is empty.
    /// </exception>
    public CliffCatalogAttribute(string @namespace, string clan)
    {
        if (@namespace is null)
        {
            throw new ArgumentNullException(nameof(@namespace));
        }

        if (clan is null)
        {
            throw new ArgumentNullException(nameof(clan));
        }

        if (@namespace.Length == 0)
        {
            throw new ArgumentException("A CLIFF namespace cannot be empty.", nameof(@namespace));
        }

        if (clan.Length == 0)
        {
            throw new ArgumentException("A CLIFF clan cannot be empty.", nameof(clan));
        }

        Namespace = @namespace;
        Clan = clan;
    }

    /// <summary>
    ///     Gets the CLIFF namespace.
    /// </summary>
    public string Namespace { get; }

    /// <summary>
    ///     Gets the CLIFF clan.
    /// </summary>
    public string Clan { get; }

    /// <summary>
    ///     Gets or sets the source language. The default is <c>en-US</c>.
    /// </summary>
    public string SourceLanguage { get; set; } = "en-US";

    /// <summary>
    ///     Gets or sets the default type tag for groups that do not set one.
    ///     The default is <c>sentence</c>.
    /// </summary>
    public string DefaultType { get; set; } = "sentence";

    /// <summary>
    ///     Gets or sets the short human-readable family title.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    ///     Gets or sets the family-level context shown to translators.
    /// </summary>
    public string? Info { get; set; }

    /// <summary>
    ///     Gets or sets the translation standards or terminology policy for the family.
    /// </summary>
    public string? Standard { get; set; }

    /// <summary>
    ///     Gets or sets prerequisite paths: glossary documents and reference material.
    /// </summary>
    public string[]? Dependencies { get; set; }
}
