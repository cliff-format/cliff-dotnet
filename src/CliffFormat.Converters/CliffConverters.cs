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
    /// <param name="text">The resource text.</param>
    /// <param name="options">The read options.</param>
    /// <returns>The resource entries and diagnostics.</returns>
    ResourceReadResult Read(string text, ResourceReadOptions options);

    /// <summary>
    ///     Writes the CLIFF model as the target resource format.
    /// </summary>
    /// <param name="document">The CLIFF document.</param>
    /// <param name="options">The write options.</param>
    /// <returns>The serialized resource text.</returns>
    string Write(CliffDocument document, ResourceWriteOptions? options = null);
}
