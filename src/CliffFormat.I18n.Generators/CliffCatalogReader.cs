using System.Text.RegularExpressions;

namespace CliffFormat.I18n.Generators;

internal sealed class CliffKeyInfo
{
    public CliffKeyInfo(string @namespace, string clan, string group, string id)
    {
        Namespace = @namespace;
        Clan = clan;
        Group = group;
        Id = id;
        Canonical = @namespace + "." + clan + (group.Length == 0 ? string.Empty : "." + group) + "." + id;
    }

    public string Namespace { get; }

    public string Clan { get; }

    public string Group { get; }

    public string Id { get; }

    public string Canonical { get; }
}

internal static class CliffCatalogReader
{
    private static readonly Regex NamespaceLine = new(@"^\s*namespace\s*:\s*(.+?)\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex ClanLine = new(@"^\s*clan\s*:\s*(.+?)\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex GroupLine = new(@"^\s*\[([^\]]+)\]\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex EntryLine = new(@"^\s*<([A-Za-z0-9_-]+)>", RegexOptions.CultureInvariant);

    public static IReadOnlyList<CliffKeyInfo> Read(string text, List<string> problems)
    {
        var keys = new List<CliffKeyInfo>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string? @namespace = null;
        string? clan = null;
        string group = string.Empty;

        using (var reader = new StringReader(text))
        {
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                Match match = NamespaceLine.Match(line);
                if (match.Success)
                {
                    @namespace = Unquote(match.Groups[1].Value);
                    continue;
                }

                match = ClanLine.Match(line);
                if (match.Success)
                {
                    clan = Unquote(match.Groups[1].Value);
                    continue;
                }

                match = GroupLine.Match(line);
                if (match.Success)
                {
                    group = Unquote(match.Groups[1].Value);
                    continue;
                }

                match = EntryLine.Match(line);
                if (!match.Success)
                {
                    continue;
                }

                if (@namespace is null || clan is null)
                {
                    problems.Add("Entry '" + match.Groups[1].Value + "' appears before 'namespace' and 'clan'.");
                    continue;
                }

                var key = new CliffKeyInfo(@namespace, clan, group, match.Groups[1].Value);
                if (seen.Add(key.Canonical))
                {
                    keys.Add(key);
                }
            }
        }

        return keys;
    }

    private static string Unquote(string value)
    {
        string trimmed = value.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[trimmed.Length - 1] == '"')
        {
            return trimmed.Substring(1, trimmed.Length - 2);
        }

        return trimmed;
    }
}
