using System.Text.RegularExpressions;

namespace CliffFormat;

internal static class CliffLanguageTag
{
    private static readonly Regex Pattern = new(
        "^(?:[A-Za-z]{2,8}|[xX])(?:-[A-Za-z0-9]{1,8})*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static bool IsValid(string? value)
    {
        return !string.IsNullOrEmpty(value) && Pattern.IsMatch(value);
    }
}
