namespace CliffFormat;

/// <summary>
///     Merges a produced glossary into an existing glossary.
/// </summary>
public static class CliffGlossaryMerger
{
    /// <summary>
    ///     Merges <paramref name="incoming" /> into <paramref name="existing" />.
    /// </summary>
    /// <param name="existing">
    ///     The reviewed glossary.
    /// </param>
    /// <param name="incoming">
    ///     The glossary produced by a translation pass.
    /// </param>
    /// <returns>
    ///     A merged glossary and one diagnostic per added, updated or conflicting
    ///     entry.
    /// </returns>
    /// <exception cref="ArgumentException">
    ///     Either document is not a glossary, or their family headers disagree.
    /// </exception>
    public static CliffGlossaryMergeResult Merge(
        CliffDocument existing,
        CliffDocument incoming)
    {
        Guard.NotNull(existing, nameof(existing));
        Guard.NotNull(incoming, nameof(incoming));

        if (existing.Header.Variant != CliffVariant.Glossary)
        {
            throw new ArgumentException("The existing document is not a glossary.", nameof(existing));
        }

        if (incoming.Header.Variant != CliffVariant.Glossary)
        {
            throw new ArgumentException("The incoming document is not a glossary.", nameof(incoming));
        }

        if (!string.Equals(existing.Header.Namespace, incoming.Header.Namespace, StringComparison.Ordinal) ||
            !string.Equals(existing.Header.Clan, incoming.Header.Clan, StringComparison.Ordinal) ||
            !string.Equals(existing.Header.SourceLanguage, incoming.Header.SourceLanguage,
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(existing.Header.TargetLanguage, incoming.Header.TargetLanguage,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Glossary headers must agree on namespace, clan, source language and target language.",
                nameof(incoming));
        }

        CliffDocument merged = CloneDocument(existing);
        var diagnostics = new List<CliffDiagnostic>();
        var groups = merged.Groups.ToDictionary(group => group.Path, StringComparer.Ordinal);
        var entries = new Dictionary<string, (CliffGroup Group, CliffEntry Entry)>(StringComparer.Ordinal);
        foreach (CliffGroup group in merged.Groups)
        {
            foreach (CliffEntry entry in group.Entries)
            {
                entries[entry.Id] = (group, entry);
            }
        }

        foreach (CliffGroup incomingGroup in incoming.Groups)
        {
            if (!groups.TryGetValue(incomingGroup.Path, out CliffGroup? group))
            {
                group = CloneGroup(incomingGroup, false);
                merged.Groups.Add(group);
                groups.Add(group.Path, group);
            }

            foreach (CliffEntry incomingEntry in incomingGroup.Entries)
            {
                if (!entries.TryGetValue(incomingEntry.Id, out (CliffGroup Group, CliffEntry Entry) existingEntry))
                {
                    CliffEntry added = CloneEntry(incomingEntry);
                    group.Entries.Add(added);
                    entries.Add(added.Id, (group, added));
                    diagnostics.Add(CliffDiagnostic.Info(
                        CliffDiagnosticCodes.GlossaryMerge,
                        $"Added glossary entry '<{incomingEntry.Id}>'.",
                        incomingEntry.Line));
                    continue;
                }

                if (!string.Equals(existingEntry.Group.Path, group.Path, StringComparison.Ordinal))
                {
                    diagnostics.Add(CliffDiagnostic.Warning(
                        CliffDiagnosticCodes.GlossaryMerge,
                        $"Entry '<{incomingEntry.Id}>' already exists in group '[{existingEntry.Group.Path}]'; the entry in '[{incomingGroup.Path}]' was not applied.",
                        incomingEntry.Line));
                    continue;
                }

                MergeEntry(existingEntry.Entry, incomingEntry, diagnostics);
            }
        }

        return new CliffGlossaryMergeResult(merged, diagnostics.AsReadOnly());
    }

    private static void MergeEntry(
        CliffEntry target,
        CliffEntry incoming,
        List<CliffDiagnostic> diagnostics)
    {
        if (!string.Equals(target.Source, incoming.Source, StringComparison.Ordinal))
        {
            diagnostics.Add(CliffDiagnostic.Warning(
                CliffDiagnosticCodes.GlossaryMerge,
                $"Entry '<{incoming.Id}>' has a different source; the existing entry was kept.",
                incoming.Line));
            return;
        }

        if (!WouldChange(target, incoming))
        {
            return;
        }

        if (target.Status is "reviewed" or "final")
        {
            diagnostics.Add(CliffDiagnostic.Warning(
                CliffDiagnosticCodes.GlossaryMerge,
                $"Entry '<{incoming.Id}>' is '{target.Status}' and was not overwritten.",
                incoming.Line));
            return;
        }

        if (incoming.Target is not null)
        {
            target.Target = incoming.Target;
        }

        if (incoming.Status is not null)
        {
            target.Status = incoming.Status;
        }

        if (incoming.Type is not null)
        {
            target.Type = incoming.Type;
        }

        if (incoming.Context is not null)
        {
            target.Context = incoming.Context;
        }

        if (incoming.MaxWidth is not null)
        {
            target.MaxWidth = incoming.MaxWidth;
        }

        if (incoming.Reviewer is not null)
        {
            target.Reviewer = incoming.Reviewer;
        }

        if (incoming.Emotions.Count > 0)
        {
            target.Emotions.Clear();
            foreach (string emotion in incoming.Emotions)
            {
                target.Emotions.Add(emotion);
            }
        }

        if (incoming.References.Count > 0)
        {
            target.References.Clear();
            foreach (string reference in incoming.References)
            {
                target.References.Add(reference);
            }
        }

        foreach (KeyValuePair<string, string> extension in incoming.Extensions)
        {
            target.Extensions[extension.Key] = extension.Value;
        }

        diagnostics.Add(CliffDiagnostic.Info(
            CliffDiagnosticCodes.GlossaryMerge,
            $"Updated glossary entry '<{incoming.Id}>'.",
            incoming.Line));
    }

    private static bool WouldChange(CliffEntry target, CliffEntry incoming)
    {
        return (incoming.Target is not null && incoming.Target != target.Target) ||
               (incoming.Status is not null && incoming.Status != target.Status) ||
               (incoming.Type is not null && incoming.Type != target.Type) ||
               (incoming.Context is not null && incoming.Context != target.Context) ||
               (incoming.MaxWidth is not null && incoming.MaxWidth != target.MaxWidth) ||
               (incoming.Reviewer is not null && incoming.Reviewer != target.Reviewer) ||
               (incoming.Emotions.Count > 0 && !incoming.Emotions.SequenceEqual(target.Emotions)) ||
               (incoming.References.Count > 0 && !incoming.References.SequenceEqual(target.References)) ||
               incoming.Extensions.Any(extension =>
                   !target.Extensions.TryGetValue(extension.Key, out string? value) ||
                   value != extension.Value);
    }

    private static CliffDocument CloneDocument(CliffDocument source)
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

    private static void CopyHeader(CliffHeader source, CliffHeader target)
    {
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

        foreach (KeyValuePair<string, int> line in source.Lines)
        {
            target.Lines[line.Key] = line.Value;
        }
    }

    private static CliffGroup CloneGroup(CliffGroup source, bool includeEntries)
    {
        var clone = new CliffGroup
        {
            Path = source.Path,
            Line = source.Line,
            Context = source.Context,
            Type = source.Type,
            MaxWidth = source.MaxWidth
        };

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

    private static CliffEntry CloneEntry(CliffEntry source)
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
}
