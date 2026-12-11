namespace CliffFormat;

/// <summary>
///     Represents one canonical entry across a translation set.
/// </summary>
/// <param name="CanonicalId">
///     The stable <c>namespace.clan.group.entry</c> ID.
/// </param>
/// <param name="Namespace">
///     The header namespace.
/// </param>
/// <param name="Clan">
///     The header clan.
/// </param>
/// <param name="SourceLanguage">
///     The source language of the set.
/// </param>
/// <param name="Source">
///     The source text.
/// </param>
/// <param name="Targets">
///     The target text keyed by BCP 47 culture.
/// </param>
public sealed record CliffTranslationUnit(
    string CanonicalId,
    string Namespace,
    string Clan,
    string SourceLanguage,
    string Source,
    IReadOnlyDictionary<string, string> Targets);
