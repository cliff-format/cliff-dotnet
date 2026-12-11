using System.Text;

namespace CliffFormat.Converters;

/// <summary>
///     Appends LF-only lines so generated resources do not depend on the host
///     operating system's newline convention.
/// </summary>
internal static class StringBuilderExtensions
{
    /// <summary>
    ///     Appends a value followed by a single LF.
    /// </summary>
    public static StringBuilder AppendLineLf(this StringBuilder builder, string value)
    {
        builder.Append(value);
        builder.Append('\n');
        return builder;
    }

    /// <summary>
    ///     Appends a single LF.
    /// </summary>
    public static StringBuilder AppendLf(this StringBuilder builder)
    {
        builder.Append('\n');
        return builder;
    }
}
