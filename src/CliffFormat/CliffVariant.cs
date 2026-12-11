namespace CliffFormat;

/// <summary>
///     Identifies the role a CLIFF file plays in a project.
/// </summary>
public enum CliffVariant
{
    /// <summary>
    ///     A normal translation file.
    /// </summary>
    Standard,

    /// <summary>
    ///     A terminology glossary, declared by <c>variant: glossary</c>.
    /// </summary>
    Glossary
}
