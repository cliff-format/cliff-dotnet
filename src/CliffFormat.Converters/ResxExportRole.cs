namespace CliffFormat.Converters;

/// <summary>
///     Selects which RESX files an export creates.
/// </summary>
public enum ResxExportRole
{
    /// <summary>
    ///     Write the neutral file and, when the target language differs, the
    ///     target-culture file.
    /// </summary>
    Both = 0,

    /// <summary>
    ///     Write only the neutral file from the source text.
    /// </summary>
    Neutral = 1,

    /// <summary>
    ///     Write only the target-culture file from the target text. A document
    ///     whose target language equals its source language produces no file.
    /// </summary>
    Target = 2
}
