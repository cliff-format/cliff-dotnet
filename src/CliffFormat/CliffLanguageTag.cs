using System.Text.RegularExpressions;

namespace CliffFormat;

internal static class CliffLanguageTag
{
    private static readonly Regex Pattern = new(
        "^(?:[A-Za-z]{2,8}|[xX])(?:-[A-Za-z0-9]{1,8})*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static bool IsValid(string? value)
    {
        return !string.IsNullOrEmpty(value) && (Pattern.IsMatch(value) || Registry.Grandfathered.Contains(value!.ToLowerInvariant()));
    }

    public static bool Registered(string value)
    {
        string tag = value.ToLowerInvariant();
        if (Registry.Grandfathered.Contains(tag) || Registry.Redundant.Contains(tag))
        {
            return true;
        }

        if (!Regex.IsMatch(tag, "^[a-z0-9]{1,8}(?:-[a-z0-9]{1,8})*$"))
        {
            return false;
        }

        string[] parts = tag.Split('-');
        if (parts[0] == "x")
        {
            return parts.Length > 1;
        }

        if (!Registry.Language.Contains(parts[0]))
        {
            return false;
        }

        int i = parts.Length > 1 && Registry.Extlang.Contains(parts[0] + "-" + parts[1]) ? 2 : 1;
        if (i < parts.Length && Registry.Script.Contains(parts[i]))
        {
            i++;
        }

        if (i < parts.Length && Registry.Region.Contains(parts[i]))
        {
            i++;
        }

        var used = new HashSet<string>(StringComparer.Ordinal);
        while (i < parts.Length && Registry.Variant.Contains(parts[i]))
        {
            if (!used.Add(parts[i++]))
            {
                return false;
            }
        }
        while (i < parts.Length)
        {
            string key = parts[i++];
            if (key == "x")
            {
                return i < parts.Length;
            }

            if (key is not ("t" or "u") || !used.Add(key) || i == parts.Length || parts[i].Length < 2)
            {
                return false;
            }

            while (i < parts.Length && parts[i].Length > 1)
            {
                i++;
            }
        }
        return true;
    }
}
