using System.Text;

namespace CliffFormat.I18n;

/// <summary>
///     Reads, merges and writes authoring documents on disk.
/// </summary>
public static class CliffCatalogFile
{
    /// <summary>
    ///     Returns the canonical path for a document:
    ///     <c>&lt;root&gt;/&lt;target-language&gt;/&lt;clan&gt;.cliff</c>.
    /// </summary>
    /// <param name="root">The localization root directory.</param>
    /// <param name="document">The document.</param>
    public static string PathFor(string root, CliffDocument document)
    {
        if (root is null)
        {
            throw new ArgumentNullException(nameof(root));
        }

        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }

        return Path.Combine(root, document.Header.TargetLanguage, document.Header.Clan + ".cliff");
    }

    /// <summary>
    ///     Merges an incoming document into an existing one.
    /// </summary>
    /// <param name="existing">The existing document.</param>
    /// <param name="incoming">The authored document.</param>
    /// <param name="options">The merge options.</param>
    public static CliffCatalogMergeResult Merge(
        CliffDocument existing,
        CliffDocument incoming,
        CliffCatalogMergeOptions? options = null)
    {
        if (existing is null)
        {
            throw new ArgumentNullException(nameof(existing));
        }

        if (incoming is null)
        {
            throw new ArgumentNullException(nameof(incoming));
        }

        options ??= new CliffCatalogMergeOptions();
        RequireCompatibleHeaders(existing, incoming);
        foreach (var document in new[] { existing, incoming })
        {
            if (document.SpecVersion != CliffVersion.V1_2)
            {
                continue;
            }

            var identity = document.InspectIdentity();
            if (!identity.Complete || identity.Conflicts.Count > 0)
            {
                throw new CliffI18nException("Cannot merge ambiguous IDs. " +
                    string.Join(", ", identity.Conflicts.Select(d => d.Message)));
            }
        }
        bool modern = existing.SpecVersion == CliffVersion.V1_2;

        var diagnostics = new List<CliffI18nDiagnostic>();
        CliffDocument merged = CliffDocumentCloner.Clone(existing);
        MergeHeader(merged.Header, incoming.Header);
        var groups = merged.Groups.ToDictionary(group => group.Path, StringComparer.Ordinal);
        int added = 0;
        int updated = 0;
        int kept = 0;

        foreach (CliffGroup incomingGroup in incoming.Groups)
        {
            if (!groups.TryGetValue(incomingGroup.Path, out CliffGroup? group))
            {
                group = CliffDocumentCloner.CloneGroup(incomingGroup, false);
                merged.Groups.Add(group);
                groups.Add(group.Path, group);
            }

            foreach (CliffEntry incomingEntry in incomingGroup.Entries)
            {
                CliffEntry? target = group.Entries.FirstOrDefault(entry =>
                    string.Equals(entry.Id, incomingEntry.Id, StringComparison.Ordinal));
                if (target is null)
                {
                    if (!options.AddNew)
                    {
                        kept++;
                        diagnostics.Add(
                            Conflict(incomingEntry, "entry is not present in the existing document", merged));
                        continue;
                    }

                    CliffEntry addedEntry = CliffDocumentCloner.CloneEntry(incomingEntry);
                    addedEntry.Status = CliffStatus.Reconcile(addedEntry, null, null, incomingEntry.Status, null, modern);
                    group.Entries.Add(addedEntry);
                    added++;
                    diagnostics.Add(Info(
                        CliffI18nDiagnosticCodes.MergeAdded,
                        $"Added entry '<{incomingEntry.Id}>'.",
                        incomingEntry,
                        merged));
                    continue;
                }

                string? previousSource = target.Source;
                string? previousTarget = target.Target;
                string? previousStatus = target.Status;

                bool reviewed = previousStatus is CliffStatus.Reviewed or CliffStatus.Final;
                if (reviewed && !options.OverwriteReviewed)
                {
                    kept++;
                    diagnostics.Add(Conflict(incomingEntry, "entry is reviewed or final and was not overwritten",
                        merged));
                    continue;
                }

                if (!string.Equals(previousSource, incomingEntry.Source, StringComparison.Ordinal) &&
                    !options.UpdateSource)
                {
                    kept++;
                    diagnostics.Add(Conflict(incomingEntry, "source text differs and source updates are disabled",
                        merged));
                    continue;
                }

                if (modern && incoming.SpecVersion == CliffVersion.V1_2 && incomingEntry.Target is not null &&
                    incoming.Resolve(incomingGroup, incomingEntry).Format != merged.Resolve(group, target).Format)
                {
                    throw new CliffI18nException($"Message format differs for [{group.Path}]<{target.Id}>.");
                }

                target.Source = incomingEntry.Source;
                if (incomingEntry.Target is not null)
                {
                    target.Target = incomingEntry.Target;
                }

                if (incomingEntry.Type is not null)
                {
                    target.Type = incomingEntry.Type;
                }

                if (incomingEntry.Context is not null)
                {
                    target.Context = incomingEntry.Context;
                }

                if (incomingEntry.MaxWidth is not null)
                {
                    target.MaxWidth = incomingEntry.MaxWidth;
                }

                if (incomingEntry.Reviewer is not null)
                {
                    target.Reviewer = incomingEntry.Reviewer;
                }

                if (incomingEntry.Emotions.Count > 0)
                {
                    target.Emotions.Clear();
                    foreach (string emotion in incomingEntry.Emotions)
                    {
                        target.Emotions.Add(emotion);
                    }
                }

                if (incomingEntry.References.Count > 0)
                {
                    target.References.Clear();
                    foreach (string reference in incomingEntry.References)
                    {
                        target.References.Add(reference);
                    }
                }

                foreach (KeyValuePair<string, string> extension in incomingEntry.Extensions)
                {
                    target.Extensions[extension.Key] = extension.Value;
                }

                target.Status = CliffStatus.Reconcile(
                    target,
                    previousSource,
                    previousTarget,
                    incomingEntry.Status,
                    previousStatus, modern);
                updated++;
                diagnostics.Add(Info(
                    CliffI18nDiagnosticCodes.MergeUpdated,
                    $"Updated entry '<{incomingEntry.Id}>'.",
                    incomingEntry,
                    merged));
            }
        }

        if (!options.KeepMissing)
        {
            var incomingIds = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (CliffGroup group in incoming.Groups)
            {
                incomingIds[group.Path] =
                    new HashSet<string>(group.Entries.Select(entry => entry.Id), StringComparer.Ordinal);
            }

            foreach (CliffGroup group in merged.Groups)
            {
                if (!incomingIds.TryGetValue(group.Path, out HashSet<string>? ids))
                {
                    continue;
                }

                for (int index = group.Entries.Count - 1; index >= 0; index--)
                {
                    if (!ids.Contains(group.Entries[index].Id))
                    {
                        group.Entries.RemoveAt(index);
                    }
                }
            }
        }

        return new CliffCatalogMergeResult(merged, diagnostics.AsReadOnly(), added, updated, kept);
    }

    /// <summary>
    ///     Writes a document, merging into the existing file when one exists.
    /// </summary>
    /// <param name="root">The localization root directory.</param>
    /// <param name="document">The authored document.</param>
    /// <param name="options">The merge and validation options.</param>
    /// <returns>The merge result for the written document.</returns>
    public static CliffCatalogMergeResult Write(
        string root,
        CliffDocument document,
        CliffCatalogMergeOptions? options = null)
    {
        options ??= new CliffCatalogMergeOptions();
        string path = PathFor(root, document);
        CliffCatalogMergeResult result;
        if (File.Exists(path))
        {
            CliffDocument existing = Cliff.Load(path);
            result = Merge(existing, document, options);
        }
        else
        {
            result = new CliffCatalogMergeResult(
                CliffDocumentCloner.Clone(document),
                Array.Empty<CliffI18nDiagnostic>(),
                document.Groups.Sum(group => group.Entries.Count),
                0,
                0);
        }

        if (options.Validate)
        {
            IReadOnlyList<CliffDiagnostic> validation = Cliff.Validate(result.Document);
            if (validation.HasErrors())
            {
                throw new CliffI18nException(
                    "The merged catalog has validation errors: " +
                    string.Join("; ",
                        validation.Where(item => item.Severity == CliffSeverity.Error).Select(item => item.Message)));
            }
        }

        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, Cliff.Serialize(result.Document), new UTF8Encoding(false));
        return result;
    }

    private static void RequireCompatibleHeaders(CliffDocument existing, CliffDocument incoming)
    {
        if (!string.Equals(existing.Header.Namespace, incoming.Header.Namespace, StringComparison.Ordinal) ||
            !string.Equals(existing.Header.Clan, incoming.Header.Clan, StringComparison.Ordinal) ||
            !string.Equals(existing.Header.SourceLanguage, incoming.Header.SourceLanguage,
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(existing.Header.TargetLanguage, incoming.Header.TargetLanguage,
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(existing.Header.VariantTag, incoming.Header.VariantTag, StringComparison.Ordinal))
        {
            throw new CliffI18nException(
                "CLIFF documents must agree on namespace, clan, source language, target language and variant.");
        }
    }

    private static void MergeHeader(CliffHeader existing, CliffHeader incoming)
    {
        existing.Version = incoming.Version ?? existing.Version;
        existing.Title = incoming.Title ?? existing.Title;
        existing.Info = incoming.Info ?? existing.Info;
        existing.Standard = incoming.Standard ?? existing.Standard;
        if (incoming.Dependencies.Count > 0)
        {
            existing.Dependencies.Clear();
            foreach (string dependency in incoming.Dependencies)
            {
                existing.Dependencies.Add(dependency);
            }
        }

        foreach (KeyValuePair<string, string> extension in incoming.Extensions)
        {
            existing.Extensions[extension.Key] = extension.Value;
        }
    }

    private static CliffI18nDiagnostic Info(string code, string message, CliffEntry entry, CliffDocument document)
    {
        return new CliffI18nDiagnostic(
            CliffSeverity.Info,
            code,
            message,
            entry.Id,
            document.Header.TargetLanguage,
            document.Header.Namespace,
            document.Header.Clan);
    }

    private static CliffI18nDiagnostic Conflict(CliffEntry entry, string reason, CliffDocument document)
    {
        return new CliffI18nDiagnostic(
            CliffSeverity.Warning,
            CliffI18nDiagnosticCodes.MergeConflict,
            $"Kept entry '<{entry.Id}>': {reason}.",
            entry.Id,
            document.Header.TargetLanguage,
            document.Header.Namespace,
            document.Header.Clan);
    }
}
