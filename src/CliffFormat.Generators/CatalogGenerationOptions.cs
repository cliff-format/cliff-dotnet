namespace CliffFormat.Generators;

/// <summary>
///     Controls the C# catalog generator.
/// </summary>
public sealed record CatalogGenerationOptions
{
    /// <summary>
    ///     Gets the generated namespace. The default is <c>CliffFormat.Generated</c>.
    /// </summary>
    public string Namespace { get; init; } = "CliffFormat.Generated";

    /// <summary>
    ///     Gets the generated class name. The default is <c>CliffCatalog</c>.
    /// </summary>
    public string ClassName { get; init; } = "CliffCatalog";

    /// <summary>
    ///     Gets whether canonical ID constants are generated.
    /// </summary>
    public bool GenerateConstants { get; init; } = true;

    /// <summary>
    ///     Gets whether the catalog also exposes one nested class per group and
    ///     one accessor per entry. The default is <see langword="false" />.
    /// </summary>
    public bool Nested { get; init; }

    /// <summary>
    ///     Gets the generated file name.
    /// </summary>
    public string FileName { get; init; } = "CliffCatalog.g.cs";
}
