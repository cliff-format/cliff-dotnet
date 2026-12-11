namespace CliffFormat.Converters;

/// <summary>
///     Converts between a CLIFF document and another localization resource format.
/// </summary>
public interface IResourceConverter
{
    /// <summary>
    ///     Gets the stable format name, such as <c>po</c> or <c>xliff</c>.
    /// </summary>
    string FormatName { get; }

    /// <summary>
    ///     Gets the conventional file extension, including the leading dot.
    /// </summary>
    string FileExtension { get; }

    /// <summary>
    ///     Reads a resource document into the CLIFF model.
    /// </summary>
    ResourceReadResult Read(string text, ResourceReadOptions options);

    /// <summary>
    ///     Writes the CLIFF model as the target resource format.
    /// </summary>
    string Write(CliffDocument document, ResourceWriteOptions? options = null);
}
