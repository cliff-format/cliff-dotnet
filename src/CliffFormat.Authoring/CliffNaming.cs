using System.Text;

namespace CliffFormat.Authoring;

/// <summary>
///     Converts C# member names to CLIFF names and back for generated accessors.
/// </summary>
public static class CliffNaming
{
    /// <summary>
    ///     Converts a PascalCase or camelCase member name to kebab case.
    /// </summary>
    /// <remarks>
    ///     Underscores and spaces become hyphens. Existing hyphens are preserved.
    ///     The result is not validated as a CLIFF name; the scanner performs that
    ///     check because the authoring package does not depend on the format
    ///     library.
    /// </remarks>
    /// <param name="name">The member name.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name" /> is <see langword="null" />.</exception>
    public static string ToKebabCase(string name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        var builder = new StringBuilder(name.Length + 8);
        for (int index = 0; index < name.Length; index++)
        {
            char character = name[index];
            if (char.IsUpper(character))
            {
                bool followsWord = index > 0 &&
                                   (char.IsLower(name[index - 1]) || char.IsDigit(name[index - 1]));
                bool endsAcronym = index > 0 &&
                                   char.IsUpper(name[index - 1]) &&
                                   index + 1 < name.Length &&
                                   char.IsLower(name[index + 1]);
                if (followsWord || endsAcronym)
                {
                    AppendSeparator(builder);
                }

                builder.Append(char.ToLowerInvariant(character));
                continue;
            }

            if (character is '_' or ' ')
            {
                AppendSeparator(builder);
                continue;
            }

            builder.Append(character);
        }

        return builder.ToString().Trim('-');
    }

    /// <summary>
    ///     Converts a CLIFF name with separators to PascalCase.
    /// </summary>
    /// <remarks>
    ///     Hyphens, underscores, dots and spaces start a new word.
    /// </remarks>
    /// <param name="name">The CLIFF name.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name" /> is <see langword="null" />.</exception>
    public static string ToPascalCase(string name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        var builder = new StringBuilder(name.Length);
        bool capitalize = true;
        foreach (char character in name)
        {
            if (character is '-' or '_' or '.' or ' ')
            {
                capitalize = true;
                continue;
            }

            builder.Append(capitalize ? char.ToUpperInvariant(character) : character);
            capitalize = false;
        }

        return builder.ToString();
    }

    private static void AppendSeparator(StringBuilder builder)
    {
        if (builder.Length > 0 && builder[builder.Length - 1] != '-')
        {
            builder.Append('-');
        }
    }
}
