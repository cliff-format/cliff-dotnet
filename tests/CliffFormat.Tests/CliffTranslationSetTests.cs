namespace CliffFormat.Tests;

public sealed class CliffTranslationSetTests
{
    [Fact]
    public void ValidateTranslationSet_accepts_matching_languages()
    {
        var documents = new[]
        {
            Document("en-US", ("save", "Save", "Save")),
            Document("zh-CN", ("save", "Save", "保存")),
            Document("ja-JP", ("save", "Save", "保存")),
        };

        var diagnostics = Cliff.ValidateTranslationSet(documents);

        Assert.DoesNotContain(diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.TranslationSet);
    }

    [Fact]
    public void ValidateTranslationSet_reports_a_missing_key()
    {
        var documents = new[]
        {
            Document("en-US", ("save", "Save", "Save"), ("cancel", "Cancel", "Cancel")),
            Document("zh-CN", ("save", "Save", "保存")),
        };

        var diagnostics = Cliff.ValidateTranslationSet(documents);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.TranslationSet &&
            diagnostic.Message.Contains("cancel", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateTranslationSet_reports_a_placeholder_mismatch()
    {
        var documents = new[]
        {
            Document("en-US", ("count", "{0} items", "{0} items")),
            Document("zh-CN", ("count", "{0} items", "{1} 项")),
        };

        var diagnostics = Cliff.ValidateTranslationSet(documents);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.TranslationSet &&
            diagnostic.Message.Contains("Placeholders", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateTranslationSet_reports_a_source_mismatch()
    {
        var documents = new[]
        {
            Document("en-US", ("save", "Save", "Save")),
            Document("zh-CN", ("save", "Store", "保存")),
        };

        var diagnostics = Cliff.ValidateTranslationSet(documents);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Message.Contains("Source text", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateTranslationSet_reports_duplicate_target_languages()
    {
        var documents = new[]
        {
            Document("en-US", ("save", "Save", "Save")),
            Document("zh-CN", ("save", "Save", "保存")),
            Document("zh-CN", ("save", "Save", "储存")),
        };

        var diagnostics = Cliff.ValidateTranslationSet(documents);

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
            "type: label",
        };

        foreach (var entry in entries)
        {
            lines.Add(string.Empty);
            lines.Add($"<{entry.Id}>");
            lines.Add($"source: {Quote(entry.Source)}");
            lines.Add($"target: {Quote(entry.Target)}");
            lines.Add("status: final");
        }

        return Cliff.Parse(string.Join('\n', lines));
    }

    private static string Quote(string value) =>
        "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
