using System.Text;

namespace CliffFormat.Converters;

/// <summary>
///     Encodes and decodes the metadata comment shared by the RESX exporter and
///     importer. A value escapes a backslash and <c>;</c> so a source, context or
///     reference that contains a metadata-looking sequence cannot inject fields
///     on re-import.
/// </summary>
internal static class ResxMetadataComment
{
    /// <summary>
    ///     Escapes a value for the semicolon-separated comment format.
    /// </summary>
    public static string Escape(string? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        return value.IndexOfAny(['\\', ';']) < 0
            ? value
            : value.Replace("\\", "\\\\").Replace(";", "\\;");
    }

    /// <summary>
    ///     Reads the key/value pairs of a metadata comment.
    /// </summary>
    public static IEnumerable<KeyValuePair<string, string>> Read(string comment)
    {
        foreach (string part in Split(comment))
        {
            int separator = part.IndexOf(':');
            if (separator <= 0)
            {
                continue;
            }

            string key = part.Substring(0, separator).Trim();
            string value = Unescape(part.Substring(separator + 1).Trim());
            yield return new KeyValuePair<string, string>(key, value);
        }
    }

    private static List<string> Split(string comment)
    {
        var parts = new List<string>();
        var current = new StringBuilder(comment.Length);
        for (int index = 0; index < comment.Length; index++)
        {
            char character = comment[index];
            if (character == '\\' && index + 1 < comment.Length)
            {
                current.Append(character);
                current.Append(comment[++index]);
                continue;
            }

            if (character == ';')
            {
                parts.Add(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(character);
        }

        parts.Add(current.ToString());
        return parts;
    }

    private static string Unescape(string value)
    {
        if (value.IndexOf('\\') < 0)
        {
            return value;
        }

        var builder = new StringBuilder(value.Length);
        for (int index = 0; index < value.Length; index++)
        {
            char character = value[index];
            if (character == '\\' && index + 1 < value.Length)
            {
                builder.Append(value[++index]);
                continue;
            }

            builder.Append(character);
        }

        return builder.ToString();
    }
}
