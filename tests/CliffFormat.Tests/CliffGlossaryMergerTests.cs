namespace CliffFormat.Tests;

public sealed class CliffGlossaryMergerTests
{
    private const string ReviewedGlossary = """
                                            CLIFF 1.1
                                            namespace: studio
                                            clan: terms
                                            source-language: zh-CN
                                            target-language: en-US
                                            variant: glossary

                                            [items]
                                            type: noun-phrase

                                            <block-of-grass>
                                            source: "草方块"
                                            target: "The Block of Grass"
                                            status: final
                                            """;

    private const string TranslatedGlossary = """
                                              CLIFF 1.1
                                              namespace: studio
                                              clan: terms
                                              source-language: zh-CN
                                              target-language: en-US
                                              variant: glossary

                                              [items]
                                              type: noun-phrase

                                              <block-of-grass>
                                              source: "草方块"
                                              target: "Grass block"
                                              status: translated
                                              """;

    [Fact]
    public void Merge_adds_a_new_entry_without_changing_the_inputs()
    {
        CliffDocument existing = Cliff.Parse(ReviewedGlossary);
        CliffDocument incoming =
            Cliff.Parse(TranslatedGlossary.Replace("<block-of-grass>", "<diamond>").Replace("草方块", "钻石"));
        incoming.Groups[0].Entries[0].Id = "diamond";

        CliffGlossaryMergeResult result = CliffGlossaryMerger.Merge(existing, incoming);

        Assert.Equal(2, result.Document.Groups[0].Entries.Count);
        Assert.Equal("The Block of Grass", existing.Groups[0].Entries[0].Target);
        Assert.Equal("Grass block", incoming.Groups[0].Entries[0].Target);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Severity == CliffSeverity.Info);
    }

    [Fact]
    public void Merge_does_not_overwrite_a_reviewed_or_final_entry()
    {
        CliffDocument existing = Cliff.Parse(ReviewedGlossary);
        CliffDocument incoming = Cliff.Parse(TranslatedGlossary);

        CliffGlossaryMergeResult result = CliffGlossaryMerger.Merge(existing, incoming);

        Assert.Equal("The Block of Grass", result.Document.Groups[0].Entries[0].Target);
        Assert.True(result.HasConflicts);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Severity == CliffSeverity.Warning &&
            diagnostic.Code == CliffDiagnosticCodes.GlossaryMerge);
    }

    [Fact]
    public void Merge_updates_an_unreviewed_entry()
    {
        CliffDocument existing = Cliff.Parse(TranslatedGlossary);
        CliffDocument incoming = Cliff.Parse(ReviewedGlossary);

        CliffGlossaryMergeResult result = CliffGlossaryMerger.Merge(existing, incoming);

        CliffEntry entry = Assert.Single(result.Document.Groups[0].Entries);
        Assert.Equal("The Block of Grass", entry.Target);
        Assert.Equal("final", entry.Status);
        Assert.False(result.HasConflicts);
    }

    [Fact]
    public void Merge_rejects_a_standard_document()
    {
        CliffDocument standard = Cliff.Parse(ReviewedGlossary.Replace("variant: glossary\n", string.Empty));

        Assert.Throws<ArgumentException>(() =>
            CliffGlossaryMerger.Merge(standard, Cliff.Parse(ReviewedGlossary)));
    }

    [Fact]
    public void Merge_rejects_a_family_header_mismatch()
    {
        CliffDocument incoming = Cliff.Parse(ReviewedGlossary.Replace("clan: terms", "clan: other-terms"));

        Assert.Throws<ArgumentException>(() =>
            CliffGlossaryMerger.Merge(Cliff.Parse(ReviewedGlossary), incoming));
    }
}
