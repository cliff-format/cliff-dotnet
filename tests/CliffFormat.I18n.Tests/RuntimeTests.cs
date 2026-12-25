namespace CliffFormat.I18n.Tests;

public sealed class RuntimeTests
{
    private static CliffI18n CreateRuntime()
    {
        CliffDocument source = TestCatalog.Document(
            "demo", "settings", "en-US", "en-US",
            new EntrySpec("video", "resolution", "Resolution"),
            new EntrySpec("video", "contrast", "Contrast", "对比度", "noun"));
        CliffDocument target = TestCatalog.Document(
            "demo", "settings", "en-US", "zh-CN",
            new EntrySpec("video", "resolution", "Resolution", "分辨率", "noun"),
            new EntrySpec("video", "contrast", "Contrast", "对比度", "noun"),
            new EntrySpec("audio", "volume", "Volume"));
        return TestCatalog.Runtime("zh-CN", source, target);
    }

    [Fact]
    public void ResolvesCanonicalColonSlashScopeAndUniqueForms()
    {
        CliffI18n i18n = CreateRuntime();
        CliffScope scope = i18n.Scope("demo", "settings", "video");

        Assert.Equal("demo.settings.video.resolution",
            i18n.Resolve("demo.settings.video.resolution", scope).CanonicalId);
        Assert.Equal("demo.settings.video.resolution",
            i18n.Resolve("demo:settings.video.resolution", scope).CanonicalId);
        Assert.Equal("demo.settings.video.resolution",
            i18n.Resolve("demo/settings/video/resolution", scope).CanonicalId);
        Assert.Equal("demo.settings.video.resolution", i18n.Resolve("video.resolution", scope).CanonicalId);
        Assert.Equal("demo.settings.video.resolution", i18n.Resolve("resolution", scope).CanonicalId);
    }

    [Fact]
    public void RendersTargetAndFallsBackToSource()
    {
        CliffI18n i18n = CreateRuntime();
        CliffScope scope = i18n.Scope("demo", "settings", "video");

        Assert.Equal("分辨率", scope["resolution"].Render());
        Assert.Equal("Volume", scope["audio.volume"].Render());
        Assert.Contains(
            i18n.Diagnostics(),
            diagnostic => diagnostic.Code == CliffI18nDiagnosticCodes.SourceFallback);
    }

    [Fact]
    public void UsesFallbackLocaleBeforeSource()
    {
        CliffDocument source = TestCatalog.Document("demo", "settings", "en-US", "en-US",
            new EntrySpec("video", "resolution", "Resolution"));
        CliffDocument translated = TestCatalog.Document("demo", "settings", "en-US", "zh-CN",
            new EntrySpec("video", "resolution", "Resolution", "分辨率"));
        var options = new CliffI18nOptions { Locale = "ja-JP", FallbackLocale = "zh-CN" };
        options.Resources.Add(source);
        options.Resources.Add(translated);
        var i18n = new CliffI18n(options);
        CliffScope scope = i18n.Scope("demo", "settings", "video");

        Assert.Equal("分辨率", scope["resolution"].Render());
        Assert.Contains(i18n.Diagnostics(), diagnostic => diagnostic.Code == CliffI18nDiagnosticCodes.FallbackUsed);
    }

    [Fact]
    public void AppliesMissingBehavior()
    {
        CliffDocument document = TestCatalog.Document("demo", "settings", "en-US", "en-US",
            new EntrySpec("video", "resolution", "Resolution"));
        var keyOptions = new CliffI18nOptions { Locale = "en-US", Missing = CliffMissingBehavior.Key };
        keyOptions.Resources.Add(document);
        Assert.Equal("missing", new CliffI18n(keyOptions).Scope("demo", "settings", "video")["missing"].Render());

        var emptyOptions = new CliffI18nOptions { Locale = "en-US", Missing = CliffMissingBehavior.Empty };
        emptyOptions.Resources.Add(document);
        Assert.Equal(string.Empty, new CliffI18n(emptyOptions).Scope("demo", "settings", "video")["missing"].Render());
    }

    [Fact]
    public void RejectsAmbiguousEntryIdsInStrictMode()
    {
        CliffDocument document = TestCatalog.Document(
            "demo", "settings", "en-US", "en-US",
            new EntrySpec("video", "resolution", "Resolution"),
            new EntrySpec("audio", "resolution", "Resolution"));
        CliffI18n i18n = TestCatalog.Runtime("en-US", document);
        CliffScope scope = i18n.Scope("demo", "settings");

        Assert.Throws<CliffAmbiguousEntryException>(() => scope["resolution"].Render());
    }

    [Fact]
    public void ReportsMetadataAndQueries()
    {
        CliffI18n i18n = CreateRuntime();
        CliffScope scope = i18n.Scope("demo", "settings", "video");

        CliffMessageMetadata metadata = scope.Meta("contrast");
        Assert.Equal("Contrast", metadata.Source);
        Assert.Equal("对比度", metadata.Target);
        Assert.Equal("noun", metadata.Type);
        Assert.Equal("demo.settings.video.contrast", metadata.EntryId);

        IReadOnlyList<CliffMessageRecord> untranslated = i18n.Untranslated();
        Assert.Contains(untranslated, record => record.Id == "volume");

        CliffStatusCounts counts = i18n.StatusCounts();
        Assert.Equal(1, counts.Initial);
        Assert.Equal(2, counts.Translated);
    }

    [Fact]
    public void ReportsDuplicateCanonicalIdsForTheSameLocale()
    {
        CliffDocument first = TestCatalog.Document("demo", "settings", "en-US", "zh-CN",
            new EntrySpec("video", "resolution", "Resolution", "分辨率"));
        CliffDocument second = TestCatalog.Document("demo", "settings", "en-US", "zh-CN",
            new EntrySpec("video", "resolution", "Resolution", "分辨率2"));
        CliffI18n i18n = TestCatalog.Runtime("zh-CN", first, second);

        Assert.Contains(i18n.Diagnostics(), diagnostic => diagnostic.Code == CliffI18nDiagnosticCodes.DuplicateEntry);
    }

    [Fact]
    public void UsesCustomIcuFunctionsAndBidiIsolation()
    {
        CliffDocument document = TestCatalog.Document(
            "demo", "settings", "en-US", "en-US",
            new EntrySpec("chat", "greeting", "Hello {$name :upper}"));

        document.Header.Format = "mf2";
        var functions = IcuFunctionRegistry.CreateDefault();
        functions.Register("upper",
            static (value, _, _) => (Convert.ToString(value) ?? string.Empty).ToUpperInvariant());

        var options = new CliffI18nOptions
        {
            Locale = "en-US",
            BidiIsolation = true,
            IcuFunctions = functions
        };
        options.Resources.Add(document);
        var i18n = new CliffI18n(options);
        CliffScope scope = i18n.Scope("demo", "settings", "chat");

        string rendered = scope["greeting"].Render(new Dictionary<string, object?> { ["name"] = "ada" });
        Assert.Contains("ADA", rendered);
        Assert.Contains("\u2068", rendered);
    }

    [Fact]
    public void MatchesMessageFormat2OffsetSelectors()
    {
        const string message =
            ".input {$count :number}\n.match {$count :offset add=1}\none {{next one}}\n* {{next many}}";
        var parameters = new Dictionary<string, object?> { ["count"] = 0 };
        Assert.Equal("next one", IcuMessageFormat.Format(message, parameters));
    }

    [Fact]
    public void ReportsInvalidIcuAndReturnsTheRawText()
    {
        CliffDocument document = TestCatalog.Document(
            "demo", "settings", "en-US", "en-US",
            new EntrySpec("chat", "broken", "Hello {$name :unknown}"));
        document.Header.Format = "mf2";
        CliffI18n i18n = TestCatalog.Runtime("en-US", document);
        CliffScope scope = i18n.Scope("demo", "settings", "chat");

        Assert.Equal("Hello {$name :unknown}", scope["broken"].Render());
        Assert.Contains(i18n.Diagnostics(), diagnostic => diagnostic.Code == CliffI18nDiagnosticCodes.FormatError);
    }
}
