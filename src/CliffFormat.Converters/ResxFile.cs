namespace CliffFormat.Converters;

/// <summary>
///     Represents one generated RESX file.
/// </summary>
/// <param name="Culture">
///     The BCP 47 culture of the file, or the source language for the neutral file.
/// </param>
/// <param name="FileName">
///     The file name, such as <c>settings.zh-CN.resx</c>.
/// </param>
/// <param name="Content">
///     The complete RESX XML.
/// </param>
/// <param name="IsNeutral">
///     Whether this is the neutral resource file.
/// </param>
public sealed record ResxFile(
    string Culture,
    string FileName,
    string Content,
    bool IsNeutral);
