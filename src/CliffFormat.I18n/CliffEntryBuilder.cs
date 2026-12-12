namespace CliffFormat.I18n;

/// <summary>
///     Builds one CLIFF entry for the authoring catalog.
/// </summary>
public sealed class CliffEntryBuilder
{
    private readonly CliffGroupBuilder _group;

    internal CliffEntryBuilder(CliffGroupBuilder group, CliffEntry entry)
    {
        _group = group;
        Entry = entry;
    }

    /// <summary>
    ///     Gets the entry being built.
    /// </summary>
    public CliffEntry Entry { get; }

    /// <summary>
    ///     Sets the source text.
    /// </summary>
    /// <param name="source">The source text.</param>
    public CliffEntryBuilder Source(string source)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        Entry.Source = source;
        return this;
    }

    /// <summary>
    ///     Sets the target text.
    /// </summary>
    /// <param name="target">The target text.</param>
    public CliffEntryBuilder Target(string? target)
    {
        Entry.Target = target;
        return this;
    }

    /// <summary>
    ///     Sets the entry type.
    /// </summary>
    /// <param name="type">A CLIFF type tag.</param>
    public CliffEntryBuilder Type(string? type)
    {
        Entry.Type = type;
        return this;
    }

    /// <summary>
    ///     Adds emotions.
    /// </summary>
    /// <param name="emotions">The emotion tags.</param>
    public CliffEntryBuilder Emotion(params string[] emotions)
    {
        if (emotions is null)
        {
            throw new ArgumentNullException(nameof(emotions));
        }

        foreach (string emotion in emotions)
        {
            Entry.Emotions.Add(emotion);
        }

        return this;
    }

    /// <summary>
    ///     Sets the workflow status.
    /// </summary>
    /// <param name="status">One of <c>initial</c>, <c>translated</c>, <c>reviewed</c> or <c>final</c>.</param>
    public CliffEntryBuilder Status(string? status)
    {
        Entry.Status = status;
        return this;
    }

    /// <summary>
    ///     Sets the translator context.
    /// </summary>
    /// <param name="context">The context text.</param>
    public CliffEntryBuilder Context(string? context)
    {
        Entry.Context = context;
        return this;
    }

    /// <summary>
    ///     Sets the display max-width in cells.
    /// </summary>
    /// <param name="cells">The maximum width.</param>
    public CliffEntryBuilder MaxWidth(int? cells)
    {
        Entry.MaxWidth = cells;
        return this;
    }

    /// <summary>
    ///     Adds references.
    /// </summary>
    /// <param name="paths">The reference paths or URLs.</param>
    public CliffEntryBuilder Reference(params string[] paths)
    {
        if (paths is null)
        {
            throw new ArgumentNullException(nameof(paths));
        }

        foreach (string path in paths)
        {
            Entry.References.Add(path);
        }

        return this;
    }

    /// <summary>
    ///     Sets the reviewer.
    /// </summary>
    /// <param name="reviewer">The reviewer name.</param>
    public CliffEntryBuilder Reviewer(string? reviewer)
    {
        Entry.Reviewer = reviewer;
        return this;
    }

    /// <summary>
    ///     Sets an <c>x-</c> extension field.
    /// </summary>
    /// <param name="name">The extension name; it must start with <c>x-</c>.</param>
    /// <param name="value">The extension value.</param>
    public CliffEntryBuilder Extension(string name, string value)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }

        if (!name.StartsWith("x-", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Extension name '{name}' must start with 'x-'.", nameof(name));
        }

        Entry.Extensions[name] = value;
        return this;
    }

    /// <summary>
    ///     Returns the owning group.
    /// </summary>
    public CliffGroupBuilder End()
    {
        return _group;
    }
}
