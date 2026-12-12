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
                Directory.Delete(root, true);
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
        var set = new CliffCatalogSetBuilder("demo", "settings");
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
            var set = new CliffCatalogSetBuilder("demo", "settings");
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
                Directory.Delete(root, true);
            }
        }
    }

    [Fact]
    public void SetBuilderWritesAndUpdatesHeaderMetadata()
    {
        string root = Path.Combine(AppContext.BaseDirectory, "cliff-i18n-header-" + Guid.NewGuid().ToString("N"));
        try
        {
            CliffCatalogSetBuilder builder = new CliffCatalogSetBuilder("demo", "settings")
                .Title("Demo settings")
                .Info("Settings shown in the demo.")
                .Standard("Keep labels short.")
                .Dependency("terms.cliff");
            builder.Group("video", group => group.Type("noun").Entry("resolution").Source("Resolution"));
            builder.WriteTo(root);

            CliffDocument written = Cliff.Load(Path.Combine(root, "en-US", "settings.cliff"));
            Assert.Equal("Demo settings", written.Header.Title);
            Assert.Equal("Settings shown in the demo.", written.Header.Info);
            Assert.Equal("Keep labels short.", written.Header.Standard);
            Assert.Equal(new[] { "terms.cliff" }, written.Header.Dependencies);

            CliffCatalogSetBuilder updated = new CliffCatalogSetBuilder("demo", "settings")
                .Title("Updated settings");
            updated.Group("video", group => group.Type("noun").Entry("resolution").Source("Resolution"));
            updated.WriteTo(root);

            CliffDocument reloaded = Cliff.Load(Path.Combine(root, "en-US", "settings.cliff"));
            Assert.Equal("Updated settings", reloaded.Header.Title);
            Assert.Equal("Settings shown in the demo.", reloaded.Header.Info);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Fact]
    public void SetBuilderConveniencesDeclareTargetsAndEntries()
    {
        CliffCatalogSetBuilder builder = new CliffCatalogSetBuilder("demo", "settings")
            .Targets("zh-CN", "ja-JP");
        builder.Group("video", group => group.Type("noun"));
        builder.Entry("video", "resolution", "Resolution");
        builder.Entry("video", "contrast", entry => entry.Source("Contrast").Emotion("objective"));

        IReadOnlyList<CliffDocument> documents = builder.BuildDocuments();

        Assert.Equal(3, documents.Count);
        Assert.All(documents, document => Assert.Equal(2, document.Groups[0].Entries.Count));
        Assert.Equal("Resolution", documents[0].Groups[0].Entries[0].Source);
        Assert.Equal(new[] { "objective" }, documents[0].Groups[0].Entries[1].Emotions);
    }

    [Fact]
    public void Builders_reject_null_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => new CliffCatalogBuilder(null!, "settings"));
        Assert.Throws<ArgumentNullException>(() => new CliffCatalogSetBuilder("demo", null!));

        var catalog = new CliffCatalogSetBuilder("demo", "settings");
        Assert.Throws<ArgumentNullException>(() => catalog.Group(null!));
        Assert.Throws<ArgumentNullException>(() => catalog.Group("video", null!));
        Assert.Throws<ArgumentNullException>(() => catalog.Targets(null!));
        Assert.Throws<ArgumentNullException>(() => catalog.Dependency(null!));
        Assert.Throws<ArgumentNullException>(() => catalog.Extension(null!, "x-value"));

        CliffCatalogSetGroupBuilder group = catalog.Group("video");
        Assert.Throws<ArgumentNullException>(() => group.Entry(null!));
        Assert.Throws<ArgumentNullException>(() => group.Emotion(null!));

        CliffCatalogSetEntryBuilder entry = group.Entry("title");
        Assert.Throws<ArgumentNullException>(() => entry.Source(null!));
        Assert.Throws<ArgumentNullException>(() => entry.Target("zh-CN", null!));
        Assert.Throws<ArgumentNullException>(() => entry.Reference(null!));
        Assert.Throws<ArgumentNullException>(() => entry.Extension(null!, "x-value"));
    }
}
