using System.Collections.ObjectModel;

namespace CliffFormat;

/// <summary>
///     Represents one parsed CLIFF document.
/// </summary>
public sealed class CliffDocument
{
    /// <summary>
    ///     Gets or sets the specification version the document declared.
    /// </summary>
    public CliffVersion SpecVersion { get; set; } = CliffVersion.Current;

    /// <summary>
    ///     Gets or sets the family-level header.
    /// </summary>
    public CliffHeader Header { get; set; } = new();

    /// <summary>
    ///     Gets the sections in authored order.
    /// </summary>
    public Collection<CliffGroup> Groups { get; } = [];

    /// <summary>
    ///     Gets or sets the source path, when the document was loaded from a file.
    /// </summary>
    public string? Path { get; set; }

    /// <summary>
    ///     Gets or sets the source text, when the document was parsed from text.
    /// </summary>
    public string? SourceText { get; set; }

    /// <summary>
    ///     Gets the repairs made by tolerant parsing.
    /// </summary>
    public Collection<CliffRepair> Repairs { get; } = [];

    /// <summary>Resolves the five inherited fields at an entry.</summary>
    public (string? Format, string? Context, string? Type, IReadOnlyList<string> Emotion, int? MaxWidth)
        Resolve(CliffGroup group, CliffEntry entry)
    {
        Guard.NotNull(group, nameof(group));
        Guard.NotNull(entry, nameof(entry));
        return Resolve(group, entry, GroupIndex());
    }

    internal Dictionary<string, CliffGroup> GroupIndex()
    {
        var groups = new Dictionary<string, CliffGroup>(StringComparer.Ordinal);
        foreach (CliffGroup group in Groups)
        {
            if (!groups.ContainsKey(group.Path))
            {
                groups.Add(group.Path, group);
            }
        }
        return groups;
    }

    internal (string? Format, string? Context, string? Type, IReadOnlyList<string> Emotion, int? MaxWidth)
        Resolve(CliffGroup group, CliffEntry entry, Dictionary<string, CliffGroup> groups)
    {
        bool modern = SpecVersion == CliffVersion.V1_2;
        string? format = Header.Format, context = null, type = null;
        IReadOnlyList<string>? emotions = null;
        int? width = null;
        void Apply(IDictionary<string, string> ops, string? fmt, string? fragment, string? kind,
            IReadOnlyList<string> tags, int? cells)
        {
            bool Clear(string key) => ops.TryGetValue(key, out string? op) && op == "clear";
            format = Clear("format") ? null : fmt ?? format;
            type = Clear("type") ? null : kind ?? type;
            width = Clear("max-width") ? null : cells ?? width;
            emotions = Clear("emotion") ? null : tags.Count > 0 ? tags : emotions;
            if (Clear("context"))
            {
                context = null;
            }
            else if (fragment is not null)
            {
                if (context is null || (ops.TryGetValue("context", out string? op) && op == "replace") ||
                    (modern && context.Length == 0))
                {
                    context = fragment;
                }
                else if (!modern || fragment.Length > 0)
                {
                    context += " " + fragment;
                }
            }
        }

        void Fold(CliffGroup g) => Apply(g.Operations, g.Format, g.Context, g.Type, g.Emotions, g.MaxWidth);
        if (modern)
        {
            for (int i = group.Path.IndexOf('.'); i >= 0; i = group.Path.IndexOf('.', i + 1))
            {
                if (groups.TryGetValue(group.Path[..i], out CliffGroup? ancestor))
                {
                    Fold(ancestor);
                }
            }
        }
        Fold(group);
        Apply(entry.Operations, entry.Format, entry.Context, entry.Type, entry.Emotions, entry.MaxWidth);
        emotions ??= [type is "dialogue" or "idiom" or "monologue" ? "neutral" : "objective"];
        return (modern ? format ?? "plain" : null, context, type, emotions, width);
    }

    /// <summary>Gets identity coverage and the conflicts for a completed structural read.</summary>
    public (bool Complete, IReadOnlyList<CliffDiagnostic> Conflicts) InspectIdentity(bool complete = true)
    {
        if (!complete)
        {
            return (false, []);
        }

        string[] lines = (SourceText ?? "").TrimStart('\uFEFF').Replace("\r\n", "\n").Split('\n');
        var index = new Dictionary<(string Code, string Key), List<(int Line, int Column, string Text)>>();
        void Add(string code, string key, int line, string fallback)
        {
            if (!index.TryGetValue((code, key), out var positions))
            {
                positions = [];
                index.Add((code, key), positions);
            }
            string raw = line > 0 && line <= lines.Length ? lines[line - 1] : fallback;
            positions.Add((line, raw.Length - raw.TrimStart(' ', '\t').Length + 1, raw));
        }
        bool known = Header.Namespace.Length > 0 && Header.Clan.Length > 0;
        foreach (CliffGroup group in Groups)
        {
            Add("group.duplicate", group.Path, group.Line, $"[{group.Path}]");
            if (!known)
            {
                continue;
            }

            foreach (CliffEntry entry in group.Entries)
            {
                Add("id.duplicate", $"{Header.Namespace}.{Header.Clan}.{group.Path}.{entry.Id}", entry.Line, $"<{entry.Id}>");
            }
        }
        var conflicts = new List<CliffDiagnostic>();
        foreach (var pair in index.Where(p => p.Value.Count > 1).OrderBy(p => p.Value[0].Line))
        {
            var first = pair.Value[0];
            conflicts.Add(new CliffDiagnostic(CliffSeverity.Error, pair.Key.Code,
                pair.Key.Key + " " + string.Join(", ", pair.Value), first.Line, first.Column)
            { Key = pair.Key.Key, Positions = pair.Value });
        }
        return (known, conflicts);
    }
}
