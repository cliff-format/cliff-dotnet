namespace CliffFormat.Authoring;

/// <summary>
///     Overrides the group metadata derived from a nested class name and its
///     XML documentation.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class CliffGroupAttribute : Attribute
{
    /// <summary>
    ///     Gets or sets the dotted group path. When omitted, the class name is
    ///     converted to kebab case and nested class names form the path.
    /// </summary>
    public string? Path { get; set; }

    /// <summary>
    ///     Gets or sets the inherited type tag.
    /// </summary>
    public string? Type { get; set; }

    /// <summary>
    ///     Gets or sets the inherited translator context.
    /// </summary>
    public string? Context { get; set; }

    /// <summary>
    ///     Gets or sets the inherited maximum display width. <c>0</c> means unset.
    /// </summary>
    public int MaxWidth { get; set; }

    /// <summary>
    ///     Gets or sets the inherited emotion tags.
    /// </summary>
    public string[]? Emotions { get; set; }
}
