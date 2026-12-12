using System.Runtime.InteropServices;

namespace CliffFormat;

/// <summary>
///     Resolves a CLIFF dependency or reference path inside a project root.
/// </summary>
public static class CliffPathResolver
{
    /// <summary>
    ///     Resolves a relative path and rejects absolute paths and paths that escape
    ///     <paramref name="projectRoot" />.
    /// </summary>
    /// <param name="projectRoot">The project root directory.</param>
    /// <param name="relativePath">The relative dependency or reference path.</param>
    /// <returns>The absolute path inside the project root.</returns>
    /// <exception cref="CliffFormatException">
    ///     The path is absolute or escapes the project root.
    /// </exception>
    public static string Resolve(string projectRoot, string relativePath)
    {
        Guard.NotNullOrWhiteSpace(projectRoot, nameof(projectRoot));
        Guard.NotNullOrWhiteSpace(relativePath, nameof(relativePath));

        if (Path.IsPathRooted(relativePath))
        {
            throw new CliffFormatException(
                $"Dependency path '{relativePath}' must be relative to the project root.",
                1,
                code: CliffDiagnosticCodes.Syntax);
        }

        string rootPath;
        string candidate;
        try
        {
            rootPath = Path.GetFullPath(projectRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            candidate = Path.GetFullPath(Path.Combine(rootPath, relativePath));
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new CliffFormatException(
                $"Dependency path '{relativePath}' is not a valid path: {exception.Message}",
                1,
                code: CliffDiagnosticCodes.Syntax,
                innerException: exception);
        }

        string prefix = rootPath + Path.DirectorySeparatorChar;
        StringComparison comparison = RuntimeInformation.IsOSPlatform(
            OSPlatform.Windows)
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (!candidate.Equals(rootPath, comparison) &&
            !candidate.StartsWith(prefix, comparison))
        {
            throw new CliffFormatException(
                $"Dependency path '{relativePath}' escapes the project root.",
                1,
                code: CliffDiagnosticCodes.Syntax);
        }

        return candidate;
    }
}
