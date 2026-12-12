namespace CliffFormat;

/// <summary>
///     Validates the lexical rules for CLIFF names and tags.
/// </summary>
/// <remarks>
///     A name is the identifier used by keys, entry IDs, group paths, and the
///     <c>namespace</c> and <c>clan</c> header values. A tag is the value of a
///     fixed-vocabulary field. The rules differ: names allow uppercase letters and
///     underscores, tags do not.
/// </remarks>
public static class CliffIdentifier
{
    /// <summary>
    ///     Returns whether <paramref name="value" /> is a valid CLIFF name.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <returns><see langword="true" /> when the value is a valid name.</returns>
    public static bool IsValidName(string? value)
    {
        if (value is null || value.Length == 0)
        {
            return false;
        }

        foreach (char character in value)
        {
            if (character is not (
                >= 'A' and <= 'Z' or
                >= 'a' and <= 'z' or
                >= '0' and <= '9' or
                '_' or '-'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Returns whether <paramref name="value" /> is a valid CLIFF tag.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <returns><see langword="true" /> when the value is a valid tag.</returns>
    public static bool IsValidTag(string? value)
    {
        if (value is null || value.Length == 0 || value[0] is < 'a' or > 'z')
        {
            return false;
        }

        foreach (char character in value)
        {
            if (character is not (>= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
            {
                return false;
            }
        }

        return true;
    }
}
