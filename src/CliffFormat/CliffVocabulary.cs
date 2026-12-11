namespace CliffFormat;

internal static class CliffVocabulary
{
    public static IReadOnlyCollection<string> TypeTags { get; } = new HashSet<string>(new[]
    {
        "noun",
        "verb",
        "adjective",
        "adverb",
        "pronoun",
        "numeral",
        "preposition",
        "conjunction",
        "particle",
        "interjection",
        "proper-noun",
        "noun-phrase",
        "verb-phrase",
        "adjective-phrase",
        "adverb-phrase",
        "fixed-phrase",
        "idiom",
        "sentence",
        "description",
        "narration",
        "dialogue",
        "monologue",
        "prompt",
        "label",
        "subtitle",
        "accessibility-cue"
    }, StringComparer.Ordinal);

    public static IReadOnlyCollection<string> EmotionTags { get; } = new HashSet<string>(new[]
    {
        "neutral",
        "objective",
        "mechanical",
        "joyful",
        "sad",
        "angry",
        "fearful",
        "surprised",
        "curious",
        "disgusted",
        "anxious",
        "calm",
        "playful",
        "serious",
        "urgent",
        "romantic",
        "hopeful",
        "grateful",
        "formal",
        "informal",
        "polite",
        "rude",
        "nostalgic"
    }, StringComparer.Ordinal);

    public static IReadOnlyCollection<string> StatusTags { get; } = new HashSet<string>(new[]
    {
        "initial",
        "translated",
        "reviewed",
        "final"
    }, StringComparer.Ordinal);

    public static IReadOnlyCollection<string> VariantTags { get; } = new HashSet<string>(new[]
    {
        "standard",
        "glossary"
    }, StringComparer.Ordinal);

    public static IReadOnlyCollection<string> GlossaryTypes { get; } = new HashSet<string>(new[]
    {
        "noun",
        "verb",
        "adjective",
        "adverb",
        "pronoun",
        "numeral",
        "preposition",
        "conjunction",
        "particle",
        "interjection",
        "proper-noun",
        "noun-phrase",
        "verb-phrase",
        "adjective-phrase",
        "adverb-phrase",
        "fixed-phrase",
        "idiom"
    }, StringComparer.Ordinal);

    public static IReadOnlyCollection<string> SpeechTypes { get; } = new HashSet<string>(new[]
    {
        "dialogue",
        "monologue",
        "idiom"
    }, StringComparer.Ordinal);
}
