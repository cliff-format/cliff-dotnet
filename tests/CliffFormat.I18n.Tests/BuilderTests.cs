namespace CliffFormat.I18n.Tests;

public sealed class BuilderTests
{
    [Fact]
    public void BuildsAndWritesCatalog()
    {
        string root = Path.Combine(AppContext.BaseDirectory, "cliff-i18n-" + Guid.NewGuid().ToString("N"));
        try
        {
            var builder = new CliffCatalogBuilder("demo", "settings", "en-US", "zh-CN");
            builder.Group("video", group => group
                .Type("noun")
                .Entry("resolution")
                .Source("Resolution")
                .Target("分辨率")
                .Status("translated"));

            CliffDocument document = builder.BuildValidated();
            Assert.Single(document.Groups);
            Assert.Single(document.Groups[0].Entries);

            CliffCatalogMergeResult result = builder.WriteTo(root);
            Assert.Equal(1, result.Added);
            string path = Path.Combine(root, "zh-CN", "settings.cliff");
            Assert.True(File.Exists(path));

            CliffDocument written = Cliff.Load(path);
            Assert.Equal("分辨率", written.Groups[0].Entries[0].Target);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void MergePreservesReviewedEntriesAndUpdatesInitialOnes()
    {
        CliffDocument existing = TestCatalog.Document(
            "demo", "settings", "en-US", "zh-CN",
            new EntrySpec("video", "resolution", "Resolution", "分辨率"));
        existing.Groups[0].Entries[0].Status = "reviewed";

        var builder = new CliffCatalogBuilder("demo", "settings", "en-US", "zh-CN");
        builder.Group("video", group => group
            .Entry("resolution").Source("Resolution (updated)").Target("分辨率2")
            .End()
            .Entry("contrast").Source("Contrast").Target("对比度"));

        CliffCatalogMergeResult result = builder.MergeInto(existing);
        Assert.Equal(1, result.Added);
        Assert.Equal(1, result.Kept);
        Assert.True(result.HasConflicts);

        CliffEntry resolution = result.Document.Groups[0].Entries.First(entry => entry.Id == "resolution");
        Assert.Equal("Resolution", resolution.Source);
        Assert.Equal("分辨率", resolution.Target);
        Assert.Equal("reviewed", resolution.Status);

        CliffEntry contrast = result.Document.Groups[0].Entries.First(entry => entry.Id == "contrast");
        Assert.Equal("translated", contrast.Status);
    }
    [Fact]
    public void SetBuilderProducesSourceAndTargetDocuments()
    {
        var set = new CliffCatalogSetBuilder("demo", "settings", "en-US");
        set.Group("video", group => group
            .Type("noun")
            .Entry("resolution")
            .Source("Resolution")
            .Type("noun")
            .Target("zh-CN", "分辨率")
            .Target("ja-JP", "解像度"));

        IReadOnlyList<CliffDocument> documents = set.BuildDocuments();

        Assert.Equal(3, documents.Count);
        CliffDocument source = documents.Single(document => document.Header.TargetLanguage == "en-US");
        Assert.Null(source.Groups[0].Entries[0].Target);
        Assert.Equal("initial", source.Groups[0].Entries[0].Status);

        CliffDocument chinese = documents.Single(document => document.Header.TargetLanguage == "zh-CN");
        Assert.Equal("分辨率", chinese.Groups[0].Entries[0].Target);
        Assert.Equal("translated", chinese.Groups[0].Entries[0].Status);

        foreach (CliffDocument document in documents)
        {
            Assert.False(Cliff.Validate(document).HasErrors());
        }
    }
    [Fact]
    public void RuntimeLoadsEveryFileUnderADirectory()
    {
        string root = Path.Combine(AppContext.BaseDirectory, "cliff-i18n-dir-" + Guid.NewGuid().ToString("N"));
        try
        {
            var set = new CliffCatalogSetBuilder("demo", "settings", "en-US");
            set.Group("video", group => group
                .Type("noun")
                .Entry("resolution")
                .Source("Resolution")
                .Target("zh-CN", "分辨率"));
            set.WriteTo(root);

            var options = new CliffI18nOptions { Locale = "zh-CN" };
            var i18n = new CliffI18n(options);
            i18n.AddDirectory(root);

            Assert.Equal(2, i18n.Documents.Count);
            Assert.Equal("分辨率", i18n.Scope("demo", "settings", "video")["resolution"].Render());
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
