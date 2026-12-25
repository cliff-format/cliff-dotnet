namespace CliffFormat.I18n;

internal static class CliffDocumentCloner
{
    public static CliffDocument Clone(CliffDocument source)
    {
        var clone = new CliffDocument
        {
            SpecVersion = source.SpecVersion,
            Path = source.Path
        };
        CopyHeader(source.Header, clone.Header);
        foreach (CliffGroup group in source.Groups)
        {
            clone.Groups.Add(CloneGroup(group, true));
        }

        return clone;
    }

    public static CliffGroup CloneGroup(CliffGroup source, bool includeEntries)
    {
        var clone = new CliffGroup
        {
            Path = source.Path,
            Line = source.Line,
            Context = source.Context,
            Type = source.Type,
            MaxWidth = source.MaxWidth
        };
        clone.Format = source.Format;
        foreach (var pair in source.Operations)
        {
            clone.Operations[pair.Key] = pair.Value;
        }

        foreach (string emotion in source.Emotions)
        {
            clone.Emotions.Add(emotion);
        }

        foreach (KeyValuePair<string, string> extension in source.Extensions)
        {
            clone.Extensions[extension.Key] = extension.Value;
        }

        if (includeEntries)
        {
            foreach (CliffEntry entry in source.Entries)
            {
                clone.Entries.Add(CloneEntry(entry));
            }
        }

        return clone;
    }

    public static CliffEntry CloneEntry(CliffEntry source)
    {
        var clone = new CliffEntry
        {
            Id = source.Id,
            Line = source.Line,
            Source = source.Source,
            Target = source.Target,
            Type = source.Type,
            Status = source.Status,
            Context = source.Context,
            MaxWidth = source.MaxWidth,
            Reviewer = source.Reviewer
        };
        clone.Format = source.Format;
        foreach (var pair in source.Operations)
        {
            clone.Operations[pair.Key] = pair.Value;
        }

        foreach (string emotion in source.Emotions)
        {
            clone.Emotions.Add(emotion);
        }

        foreach (string reference in source.References)
        {
            clone.References.Add(reference);
        }

        foreach (KeyValuePair<string, string> extension in source.Extensions)
        {
            clone.Extensions[extension.Key] = extension.Value;
        }

        return clone;
    }

    public static void CopyHeader(CliffHeader source, CliffHeader target)
    {
        target.Format = source.Format;
        foreach (var pair in source.Operations)
        {
            target.Operations[pair.Key] = pair.Value;
        }

        target.Namespace = source.Namespace;
        target.Clan = source.Clan;
        target.SourceLanguage = source.SourceLanguage;
        target.TargetLanguage = source.TargetLanguage;
        target.Version = source.Version;
        target.VariantTag = source.VariantTag;
        target.Title = source.Title;
        target.Info = source.Info;
        target.Standard = source.Standard;
        foreach (string dependency in source.Dependencies)
        {
            target.Dependencies.Add(dependency);
        }

        foreach (KeyValuePair<string, string> extension in source.Extensions)
        {
            target.Extensions[extension.Key] = extension.Value;
        }
    }
}
