namespace CliffFormat.I18n.Tests;

internal sealed class EntrySpec
{
    public EntrySpec(string group, string id, string source, string? target = null, string? type = null)
    {
        Group = group;
        Id = id;
        Source = source;
        Target = target;
        Type = type;
    }

    public string Group { get; }

    public string Id { get; }

    public string Source { get; }

    public string? Target { get; }

    public string? Type { get; }
}

internal static class TestCatalog
{
    public static CliffDocument Document(
        string @namespace,
        string clan,
        string sourceLanguage,
        string targetLanguage,
        params EntrySpec[] entries)
    {
        var document = new CliffDocument { SpecVersion = CliffVersion.Current };
        document.Header.Namespace = @namespace;
        document.Header.Clan = clan;
        document.Header.SourceLanguage = sourceLanguage;
        document.Header.TargetLanguage = targetLanguage;

        var groups = new Dictionary<string, CliffGroup>(StringComparer.Ordinal);
        foreach (EntrySpec spec in entries)
        {
            if (!groups.TryGetValue(spec.Group, out CliffGroup? group))
            {
                group = new CliffGroup { Path = spec.Group };
                groups.Add(spec.Group, group);
                document.Groups.Add(group);
            }

            group.Entries.Add(new CliffEntry
            {
                Id = spec.Id,
                Source = spec.Source,
                Target = spec.Target,
                Type = spec.Type,
                Status = spec.Target is null ? "initial" : "translated",
            });
        }

        return document;
    }

    public static CliffI18n Runtime(string locale = "zh-CN", params CliffDocument[] documents)
    {
        var options = new CliffI18nOptions { Locale = locale };
        foreach (CliffDocument document in documents)
        {
            options.Resources.Add(document);
        }

        return new CliffI18n(options);
    }
}
