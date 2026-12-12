namespace CliffFormat.Authoring;

/// <summary>
///     Marks a <c>const string</c> field as one CLIFF entry. The field value is
///     the source text; the member name becomes the entry ID.
/// </summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class CliffMessageAttribute : Attribute
{
    /// <summary>
    ///     Gets or sets an explicit entry ID. When omitted, the member name is
    ///     converted to kebab case.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    ///     Gets or sets the type tag, overriding the group type.
    /// </summary>
    public string? Type { get; set; }

    /// <summary>
    ///     Gets or sets the entry context, overriding the XML summary.
    /// </summary>
    public string? Context { get; set; }

    /// <summary>
    ///     Gets or sets the maximum display width. <c>0</c> means unset.
    /// </summary>
    public int MaxWidth { get; set; }

    /// <summary>
    ///     Gets or sets the emotion tags.
    /// </summary>
    public string[]? Emotions { get; set; }

    /// <summary>
    ///     Gets or sets the latest human reviewer identifier.
    /// </summary>
    [Obsolete("Reviewer is translation data; set it in the CLIFF document instead.")]
    public string? Reviewer { get; set; }
}
