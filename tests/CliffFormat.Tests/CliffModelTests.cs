namespace CliffFormat.Tests;

using System.Collections.ObjectModel;

public sealed class CliffModelTests
{
    [Fact]
    public void Document_defaults_to_the_current_version_and_no_groups()
    {
        var document = new CliffDocument
        {
            Header = new CliffHeader
            {
                Namespace = "demo",
                Clan = "settings",
                SourceLanguage = "en-US",
                TargetLanguage = "zh-CN",
            },
        };

        Assert.Equal(CliffVersion.Current, document.SpecVersion);
        Assert.Equal(CliffVariant.Standard, document.Header.Variant);
        Assert.Empty(document.Groups);
        Assert.Empty(document.Header.Dependencies);
    }

    [Fact]
    public void Entry_holds_ids_and_text_verbatim()
    {
        var entry = new CliffEntry
        {
            Id = "Save-As",
            Source = "Save as",
            Target = "另存为",
            Status = "final",
        };

        Assert.Equal("Save-As", entry.Id);
        Assert.Equal("另存为", entry.Target);
        Assert.Equal("final", entry.Status);
        Assert.Empty(entry.Emotions);
        Assert.Empty(entry.References);
    }

    [Fact]
    public void Public_collections_are_exposed_as_read_only_wrappers()
    {
        var document = new CliffDocument
        {
            Header = new CliffHeader
            {
                Namespace = "demo",
                Clan = "settings",
                SourceLanguage = "en-US",
                TargetLanguage = "zh-CN",
            },
        };
        var group = new CliffGroup { Path = "main", Type = "label" };
        var entry = new CliffEntry
        {
            Id = "a",
            Source = "A",
            Target = "甲",
            Status = "final",
        };
        group.Entries.Add(entry);
        entry.Emotions.Add("calm");
        document.Groups.Add(group);

        Assert.IsType<ReadOnlyCollection<string>>(group.GetEffectiveEmotions(entry));
        Assert.IsType<ReadOnlyCollection<CliffDiagnostic>>(Cliff.Validate(document));
        Assert.IsType<ReadOnlyCollection<CliffVersion>>(CliffVersion.Supported);
    }
}
