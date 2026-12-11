namespace CliffFormat;

/// <summary>
///     Defines stable diagnostic codes.
/// </summary>
public static class CliffDiagnosticCodes
{
    /// <summary>
    ///     The version line names a version that is invalid or unsupported.
    /// </summary>
    public const string UnsupportedVersion = "cliff.version.unsupported";

    /// <summary>
    ///     The document has a syntax error.
    /// </summary>
    public const string Syntax = "cliff.syntax";

    /// <summary>
    ///     A required field is missing.
    /// </summary>
    public const string RequiredField = "cliff.field.required";

    /// <summary>
    ///     A field appears more than once in one scope.
    /// </summary>
    public const string DuplicateField = "cliff.field.duplicate";

    /// <summary>
    ///     A key is neither standard nor an <c>x-</c> extension.
    /// </summary>
    public const string UnknownField = "cliff.field.unknown";

    /// <summary>
    ///     A tag is not in its closed vocabulary.
    /// </summary>
    public const string InvalidTag = "cliff.tag.invalid";

    /// <summary>
    ///     An identifier is not a valid name.
    /// </summary>
    public const string InvalidName = "cliff.name.invalid";

    /// <summary>
    ///     A language tag is not a plausible BCP 47 tag.
    /// </summary>
    public const string InvalidLanguage = "cliff.language.invalid";

    /// <summary>
    ///     An integer field is malformed or out of range.
    /// </summary>
    public const string InvalidInteger = "cliff.integer.invalid";

    /// <summary>
    ///     A quoted string is malformed.
    /// </summary>
    public const string InvalidString = "cliff.string.invalid";

    /// <summary>
    ///     Two entries have the same ID.
    /// </summary>
    public const string DuplicateEntryId = "cliff.entry.duplicate";

    /// <summary>
    ///     Two documents in one project use the same canonical ID.
    /// </summary>
    public const string DuplicateCanonicalId = "cliff.entry.canonical-duplicate";

    /// <summary>
    ///     A rendered target is wider than its effective <c>max-width</c>.
    /// </summary>
    public const string Width = "cliff.width";

    /// <summary>
    ///     A translation set has inconsistent keys, sources, cultures or placeholders.
    /// </summary>
    public const string TranslationSet = "cliff.translation-set";

    /// <summary>
    ///     A glossary merge added, updated or rejected an entry.
    /// </summary>
    public const string GlossaryMerge = "cliff.glossary.merge";

    /// <summary>
    ///     Two sections have the same group path.
    /// </summary>
    public const string DuplicateGroup = "cliff.group.duplicate";

    /// <summary>
    ///     A translated, reviewed or final entry has no target text.
    /// </summary>
    public const string TargetRequired = "cliff.entry.target-required";

    /// <summary>
    ///     An entry's status contradicts the presence of its target text.
    /// </summary>
    public const string StatusConsistency = "cliff.entry.status";

    /// <summary>
    ///     An ICU message has unbalanced braces.
    /// </summary>
    public const string IcuBraceBalance = "cliff.icu.brace-balance";

    /// <summary>
    ///     An ICU message has malformed syntax beyond brace balance.
    /// </summary>
    public const string IcuMalformed = "cliff.icu.malformed";

    /// <summary>
    ///     A configurable resource limit was exceeded.
    /// </summary>
    public const string LimitExceeded = "cliff.limit";

    /// <summary>
    ///     The file layout disagrees with the header.
    /// </summary>
    public const string LayoutMismatch = "cliff.layout";

    /// <summary>
    ///     A style recommendation was not followed.
    /// </summary>
    public const string Style = "cliff.style";

    /// <summary>
    ///     A converter met input it cannot represent without loss.
    /// </summary>
    public const string UnsupportedFeature = "cliff.converter.unsupported";
}
