namespace CliffFormat.Converters;

/// <summary>
///     Selects the key written into a RESX data element.
/// </summary>
public enum ResxKeyStyle
{
    /// <summary>
    ///     Use the canonical ID: <c>namespace.clan.group-path.entry-id</c>.
    /// </summary>
    CanonicalId,

    /// <summary>
    ///     Use the entry ID alone. This can collide across groups.
    /// </summary>
    EntryId
}
