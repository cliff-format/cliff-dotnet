namespace CliffFormat.Generators;

/// <summary>
///     Represents one file produced by a generator.
/// </summary>
/// <param name="FileName">
///     The suggested file name.
/// </param>
/// <param name="Content">
///     The complete file content.
/// </param>
public sealed record GeneratedFile(string FileName, string Content);
