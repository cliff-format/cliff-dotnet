namespace CliffFormat.I18n;

/// <summary>
///     Describes one loaded CLIFF document.
/// </summary>
public sealed class CliffFile
{
    internal CliffFile(
        string? filePath,
        string @namespace,
        string clan,
        string locale,
        string sourceLanguage,
        string text,
        CliffDocument document)
    {
        FilePath = filePath;
        Namespace = @namespace;
        Clan = clan;
        Locale = locale;
        SourceLanguage = sourceLanguage;
        Text = text;
        Document = document;
    }

    /// <summary>
    ///     Gets the source path, when the document was loaded from a file.
    /// </summary>
    public string? FilePath { get; }

    /// <summary>
    ///     Gets the namespace.
    /// </summary>
    public string Namespace { get; }

    /// <summary>
    ///     Gets the clan.
    /// </summary>
    public string Clan { get; }

    /// <summary>
    ///     Gets the target language.
    /// </summary>
    public string Locale { get; }

    /// <summary>
    ///     Gets the source language.
    /// </summary>
    public string SourceLanguage { get; }

    /// <summary>
    ///     Gets the serialized CLIFF text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets the parsed document.
    /// </summary>
    public CliffDocument Document { get; }
}
