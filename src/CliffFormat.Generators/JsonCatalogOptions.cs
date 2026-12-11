namespace CliffFormat.Generators;

/// <summary>
///     Controls the JSON catalog generator.
/// </summary>
public sealed record JsonCatalogOptions
{
    /// <summary>
    ///     Gets the generated file name.
    /// </summary>
    public string FileName { get; init; } = "cliff-catalog.json";

    /// <summary>
    ///     Gets whether the JSON is indented.
    /// </summary>
    public bool Indented { get; init; } = true;
}
