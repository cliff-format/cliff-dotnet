namespace CliffFormat.I18n;

/// <summary>
///     Builds one CLIFF group for the authoring catalog.
/// </summary>
public sealed class CliffGroupBuilder
{
    private readonly CliffCatalogBuilder _catalog;
    private readonly CliffGroup _group;

    internal CliffGroupBuilder(CliffCatalogBuilder catalog, CliffGroup group)
    {
        _catalog = catalog;
        _group = group;
    }

    /// <summary>
    ///     Gets the group being built.
    /// </summary>
    public CliffGroup Group => _group;

    /// <summary>
    ///     Sets the inherited entry type.
    /// </summary>
    /// <param name="type">A CLIFF type tag.</param>
    public CliffGroupBuilder Type(string? type)
    {
        _group.Type = type;
        return this;
    }

    /// <summary>
    ///     Adds inherited emotions.
    /// </summary>
    /// <param name="emotions">The emotion tags.</param>
    public CliffGroupBuilder Emotion(params string[] emotions)
    {
        foreach (string emotion in emotions)
        {
            _group.Emotions.Add(emotion);
        }

        return this;
    }

    /// <summary>
    ///     Sets the inherited context.
    /// </summary>
    /// <param name="context">The context text.</param>
    public CliffGroupBuilder Context(string? context)
    {
        _group.Context = context;
        return this;
    }

    /// <summary>
    ///     Sets the inherited max-width.
    /// </summary>
    /// <param name="cells">The maximum width in cells.</param>
    public CliffGroupBuilder MaxWidth(int? cells)
    {
        _group.MaxWidth = cells;
        return this;
    }

    /// <summary>
    ///     Sets an <c>x-</c> extension field.
    /// </summary>
    /// <param name="name">The extension name; it must start with <c>x-</c>.</param>
    /// <param name="value">The extension value.</param>
    public CliffGroupBuilder Extension(string name, string value)
    {
        if (!name.StartsWith("x-", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Extension name '{name}' must start with 'x-'.", nameof(name));
        }

        _group.Extensions[name] = value;
        return this;
    }

    /// <summary>
    ///     Creates or returns an entry in this group.
    /// </summary>
    /// <param name="id">The entry ID.</param>
    public CliffEntryBuilder Entry(string id)
    {
        if (!CliffIdentifier.IsValidName(id))
        {
            throw new ArgumentException($"'{id}' is not a valid CLIFF entry ID.", nameof(id));
        }

        CliffEntry? existing = _group.Entries.FirstOrDefault(entry => string.Equals(entry.Id, id, StringComparison.Ordinal));
        if (existing is null)
        {
            existing = new CliffEntry { Id = id };
            _group.Entries.Add(existing);
        }

        return new CliffEntryBuilder(this, existing);
    }

    /// <summary>
    ///     Returns the owning catalog builder.
    /// </summary>
    public CliffCatalogBuilder End()
    {
        return _catalog;
    }
}
