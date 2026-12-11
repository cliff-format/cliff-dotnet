using CliffFormat.Converters;

namespace CliffFormat.Tests;

public sealed class ResourceConverterTests
{
    private const string Source = """
        CLIFF 1.1
        namespace: demo
        clan: settings
        source-language: en-US
        target-language: zh-CN

        [video]
        type: label

        <fullscreen>
        source: "Fullscreen"
        target: "全屏"
        status: final
        """;

    private static readonly ResourceReadOptions ReadOptions = new()
    {
        Namespace = "demo",
        Clan = "settings",
        SourceLanguage = "en-US",
        TargetLanguage = "zh-CN",
    };

    [Fact]
    public void Json_round_trips_with_metadata()
    {
        var converter = new JsonResourceConverter();
        var text = converter.Write(Cliff.Parse(Source));
        var result = converter.Read(text, ReadOptions);

        Assert.False(result.HasErrors);
        Assert.Equal("全屏", result.Document.Groups[0].Entries[0].Target);
    }

    [Fact]
    public void Json_flat_output_can_be_read()
    {
        var converter = new JsonResourceConverter();
        var text = converter.Write(Cliff.Parse(Source), new ResourceWriteOptions
        {
            IncludeMetadata = false,
        });
        var result = converter.Read(text, ReadOptions);

        Assert.Equal("全屏", result.Document.Groups[0].Entries[0].Target);
    }

    [Fact]
    public void Csv_round_trips_source_and_target()
    {
        var converter = new CsvResourceConverter();
        var text = converter.Write(Cliff.Parse(Source));
        var result = converter.Read(text, ReadOptions);
        var entry = result.Document.Groups[0].Entries[0];

        Assert.Equal("Fullscreen", entry.Source);
        Assert.Equal("全屏", entry.Target);
    }

    [Fact]
    public void Po_round_trips_source_and_target()
    {
        var converter = new PoResourceConverter();
        var text = converter.Write(Cliff.Parse(Source));
        var result = converter.Read(text, ReadOptions);
        var entry = result.Document.Groups[0].Entries[0];

        Assert.Equal("Fullscreen", entry.Source);
        Assert.Equal("全屏", entry.Target);
    }

    [Fact]
    public void Android_round_trips_target()
    {
        var converter = new AndroidResourceConverter();
        var text = converter.Write(Cliff.Parse(Source));
        var result = converter.Read(text, ReadOptions);

        Assert.Equal("全屏", result.Document.Groups[0].Entries[0].Target);
    }

    [Fact]
    public void Android_round_trip_preserves_canonical_ids_and_status()
    {
        var converter = new AndroidResourceConverter();
        var first = converter.Read(converter.Write(Cliff.Parse(Source)), ReadOptions);
        var group = Assert.Single(first.Document.Groups);
        var entry = Assert.Single(group.Entries);

        Assert.Equal("video", group.Path);
        Assert.Equal("fullscreen", entry.Id);
        Assert.Equal("final", entry.Status);

        var second = converter.Read(converter.Write(first.Document), ReadOptions);
        Assert.Equal("fullscreen", Assert.Single(second.Document.Groups[0].Entries).Id);
    }

    [Fact]
    public void Ios_round_trips_target()
    {
        var converter = new IosResourceConverter();
        var text = converter.Write(Cliff.Parse(Source));
        var result = converter.Read(text, ReadOptions);

        Assert.Equal("全屏", result.Document.Groups[0].Entries[0].Target);
    }

    [Fact]
    public void Xliff_round_trips_source_and_target()
    {
        var converter = new XliffResourceConverter();
        var text = converter.Write(Cliff.Parse(Source));
        var result = converter.Read(text, ReadOptions);
        var entry = result.Document.Groups[0].Entries[0];

        Assert.Equal("Fullscreen", entry.Source);
        Assert.Equal("全屏", entry.Target);
        Assert.Equal("final", entry.Status);
    }

    [Fact]
    public void Xliff_import_reads_the_segment_state()
    {
        const string xliff = """
            <?xml version="1.0" encoding="utf-8"?>
            <xliff xmlns="urn:oasis:names:tc:xliff:document:2.0" version="2.0" srcLang="en-US" trgLang="zh-CN">
              <file id="f1" original="settings">
                <unit id="demo.settings.video.fullscreen">
                  <segment state="reviewed">
                    <source>Fullscreen</source>
                    <target>全屏</target>
                  </segment>
                </unit>
              </file>
            </xliff>
            """;

        var result = new XliffResourceConverter().Read(xliff, ReadOptions);
        Assert.Equal("reviewed", result.Document.Groups[0].Entries[0].Status);
    }

    [Fact]
    public void Po_plural_forms_produce_a_warning()
    {
        const string po = """
            msgctxt "demo.settings.video.fullscreen"
            msgid "Fullscreen"
            msgid_plural "Fullscreens"
            msgstr[0] "全屏"
            msgstr[1] "全屏s"
            """;

        var result = new PoResourceConverter().Read(po, ReadOptions);

        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.UnsupportedFeature);
    }

    [Fact]
    public void Fluent_round_trips_with_key_comments()
    {
        var converter = new FluentResourceConverter();
        var text = converter.Write(Cliff.Parse(Source));
        var result = converter.Read(text, ReadOptions);

        Assert.Equal("全屏", result.Document.Groups[0].Entries[0].Target);
    }

    [Fact]
    public void Yaml_round_trips_with_metadata()
    {
        var converter = new YamlResourceConverter();
        var text = converter.Write(Cliff.Parse(Source));
        var result = converter.Read(text, ReadOptions);

        Assert.Equal("全屏", result.Document.Groups[0].Entries[0].Target);
    }
}
