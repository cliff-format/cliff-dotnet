using CliffFormat.Converters;

namespace CliffFormat.Tests;

public sealed class ConverterInteropTests
{
    private static readonly ResourceReadOptions Options = new()
    {
        Namespace = "demo",
        Clan = "settings",
        SourceLanguage = "en-US",
        TargetLanguage = "zh-CN"
    };

    [Fact]
    public void Xliff_21_from_a_cat_tool_is_imported()
    {
        ResourceReadResult result = new XliffResourceConverter().Read(Fixture("settings.xlf"), Options);

        Assert.False(result.HasErrors);
        CliffGroup group = Assert.Single(result.Document.Groups);
        Assert.Equal("video", group.Path);
        Assert.Equal(2, group.Entries.Count);
        Assert.Equal("全屏", group.Entries[0].Target);
        AssertValid(result.Document);
    }

    [Fact]
    public void Gettext_po_from_a_standard_tool_is_imported()
    {
        ResourceReadResult result = new PoResourceConverter().Read(Fixture("settings.po"), Options);

        Assert.False(result.HasErrors);
        var entries = result.Document.Groups.SelectMany(group => group.Entries).ToList();
        Assert.Equal(3, entries.Count);
        Assert.Contains(entries, entry => entry.Target == "分辨率");
        CliffEntry untranslated = Assert.Single(entries, entry => entry.Target is null);
        Assert.Equal("initial", untranslated.Status);
        AssertValid(result.Document);
    }

    [Fact]
    public void Fluent_resource_from_a_standard_tool_is_imported()
    {
        ResourceReadResult result = new FluentResourceConverter().Read(Fixture("settings.ftl"), Options);

        Assert.False(result.HasErrors);
        Assert.Equal(2, result.Document.Groups.SelectMany(group => group.Entries).Count());
        Assert.Contains(
            result.Document.Groups.SelectMany(group => group.Entries),
            entry => entry.Target == "Fullscreen");
        AssertValid(result.Document);
    }

    [Fact]
    public void Android_aapt_resource_is_imported()
    {
        ResourceReadResult result = new AndroidResourceConverter().Read(Fixture("strings-android.xml"), Options);

        Assert.False(result.HasErrors);
        Assert.Equal(2, result.Document.Groups.SelectMany(group => group.Entries).Count());
        Assert.Contains(
            result.Document.Groups.SelectMany(group => group.Entries),
            entry => entry.Target == "全屏");
        AssertValid(result.Document);
    }

    [Fact]
    public void Apple_strings_resource_is_imported()
    {
        ResourceReadResult result = new IosResourceConverter().Read(Fixture("Localizable.strings"), Options);

        Assert.False(result.HasErrors);
        CliffGroup group = Assert.Single(result.Document.Groups);
        Assert.Equal("video", group.Path);
        Assert.Equal(2, group.Entries.Count);
        Assert.Equal("分辨率", group.Entries[1].Target);
        AssertValid(result.Document);
    }

    private static string Fixture(string name)
    {
        return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Interop", name));
    }

    private static void AssertValid(CliffDocument document)
    {
        Assert.DoesNotContain(
            Cliff.Validate(document),
            diagnostic => diagnostic.Severity == CliffSeverity.Error);
    }
}
