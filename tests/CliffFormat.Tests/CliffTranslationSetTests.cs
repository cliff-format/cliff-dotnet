namespace CliffFormat.Tests;

public sealed class CliffTranslationSetTests
{
    [Fact]
    public void ValidateTranslationSet_accepts_matching_languages()
    {
        CliffDocument[] documents = new[]
        {
            Document("en-US", ("save", "Save", "Save")),
            Document("zh-CN", ("save", "Save", "保存")),
            Document("ja-JP", ("save", "Save", "保存"))
        };

        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.ValidateTranslationSet(documents);

        Assert.DoesNotContain(diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.TranslationSet);
    }

    [Fact]
    public void ValidateTranslationSet_reports_a_missing_key()
    {
        CliffDocument[] documents = new[]
        {
            Document("en-US", ("save", "Save", "Save"), ("cancel", "Cancel", "Cancel")),
            Document("zh-CN", ("save", "Save", "保存"))
        };

        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.ValidateTranslationSet(documents);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.TranslationSet &&
            diagnostic.Message.Contains("cancel", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateTranslationSet_reports_a_placeholder_mismatch()
    {
        CliffDocument[] documents = new[]
        {
            Document("en-US", ("count", "{0} items", "{0} items")),
            Document("zh-CN", ("count", "{0} items", "{1} 项"))
        };

        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.ValidateTranslationSet(documents);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.TranslationSet &&
            diagnostic.Message.Contains("Placeholders", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateTranslationSet_reports_a_source_mismatch()
    {
        CliffDocument[] documents = new[]
        {
            Document("en-US", ("save", "Save", "Save")),
            Document("zh-CN", ("save", "Store", "保存"))
        };

        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.ValidateTranslationSet(documents);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Message.Contains("Source text", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateTranslationSet_reports_duplicate_target_languages()
    {
        CliffDocument[] documents = new[]
        {
            Document("en-US", ("save", "Save", "Save")),
            Document("zh-CN", ("save", "Save", "保存")),
            Document("zh-CN", ("save", "Save", "储存"))
        };

        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.ValidateTranslationSet(documents);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Message.Contains("more than one document", StringComparison.Ordinal));
    }

    private static CliffDocument Document(
        string targetLanguage,
        params (string Id, string Source, string Target)[] entries)
    {
        var lines = new List<string>
        {
            "CLIFF 1.1",
            "namespace: demo",
            "clan: notices",
            "source-language: en-US",
            $"target-language: {targetLanguage}",
            string.Empty,
            "[missing]",
            "type: label"
        };

        foreach ((string Id, string Source, string Target) entry in entries)
        {
            lines.Add(string.Empty);
            lines.Add($"<{entry.Id}>");
            lines.Add($"source: {Quote(entry.Source)}");
            lines.Add($"target: {Quote(entry.Target)}");
            lines.Add("status: final");
        }

        return Cliff.Parse(string.Join('\n', lines));
    }

    private static string Quote(string value)
    {
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}
