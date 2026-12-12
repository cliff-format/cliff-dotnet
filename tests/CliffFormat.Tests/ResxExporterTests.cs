using System.Xml.Linq;
using CliffFormat.Converters;

namespace CliffFormat.Tests;

public sealed class ResxExporterTests
{
    private const string Source = """
                                  CLIFF 1.1
                                  namespace: demo
                                  clan: settings
                                  source-language: en-US
                                  target-language: zh-CN

                                  [video]
                                  type: label
                                  max-width: 12

                                  <resolution>
                                  source: "Resolution & <detail>"
                                  target: "分辨率"
                                  status: final

                                  <draft>
                                  source: "Draft"
                                  status: initial
                                  """;

    [Fact]
    public void Export_writes_neutral_and_target_files()
    {
        CliffDocument document = Cliff.Parse(Source);

        ResxExportResult result = ResxExporter.Export(document);

        Assert.False(result.HasErrors);
        Assert.Equal(2, result.Files.Count);
        Assert.True(result.Files[0].IsNeutral);
        Assert.Equal("settings.resx", result.Files[0].FileName);
        Assert.Equal("settings.zh-CN.resx", result.Files[1].FileName);
        Assert.Equal("en-US", result.Files[0].Culture);
        Assert.Equal("zh-CN", result.Files[1].Culture);
    }

    [Fact]
    public void Export_maps_sources_targets_and_comments()
    {
        CliffDocument document = Cliff.Parse(Source);
        ResxExportResult result = ResxExporter.Export(document);

        Dictionary<string, string> neutral = ReadValues(result.Files[0]);
        Dictionary<string, string> target = ReadValues(result.Files[1]);

        Assert.Equal("Resolution & <detail>", neutral["demo.settings.video.resolution"]);
        Assert.Equal("分辨率", target["demo.settings.video.resolution"]);
        Assert.DoesNotContain("demo.settings.video.draft", target.Keys);

        string? comment = ReadComment(result.Files[1], "demo.settings.video.resolution");
        Assert.Contains("source: Resolution & <detail>", comment, StringComparison.Ordinal);
        Assert.Contains("type: label", comment, StringComparison.Ordinal);
        Assert.Contains("status: final", comment, StringComparison.Ordinal);
        Assert.Contains("max-width: 12", comment, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_can_use_entry_ids_and_omit_comments()
    {
        CliffDocument document = Cliff.Parse(Source);
        ResxExportResult result = ResxExporter.Export(document, new ResxExportOptions
        {
            KeyStyle = ResxKeyStyle.EntryId,
            IncludeComments = false
        });

        Dictionary<string, string> target = ReadValues(result.Files[1]);
        Assert.Equal("分辨率", target["resolution"]);
        Assert.Null(ReadComment(result.Files[1], "resolution"));
    }

    [Fact]
    public void Export_can_write_only_the_neutral_file()
    {
        CliffDocument document = Cliff.Parse(Source);
        ResxExportResult result = ResxExporter.Export(document, new ResxExportOptions
        {
            Role = ResxExportRole.Neutral
        });

        ResxFile file = Assert.Single(result.Files);
        Assert.True(file.IsNeutral);
        Assert.Equal("settings.resx", file.FileName);
    }

    [Fact]
    public void Export_can_write_only_the_target_file()
    {
        CliffDocument document = Cliff.Parse(Source);
        ResxExportResult result = ResxExporter.Export(document, new ResxExportOptions
        {
            Role = ResxExportRole.Target
        });

        ResxFile file = Assert.Single(result.Files);
        Assert.False(file.IsNeutral);
        Assert.Equal("settings.zh-CN.resx", file.FileName);
    }

    [Fact]
    public void Export_target_role_writes_no_file_when_the_languages_match()
    {
        CliffDocument document = Cliff.Parse(Source.Replace(
            "target-language: zh-CN",
            "target-language: en-US",
            StringComparison.Ordinal));
        ResxExportResult result = ResxExporter.Export(document, new ResxExportOptions
        {
            Role = ResxExportRole.Target
        });

        Assert.Empty(result.Files);
    }

    [Fact]
    public void Export_preserves_icu_payload()
    {
        string text = Source.Replace(
            "source: \"Resolution & <detail>\"",
            "source: \"{count, plural, one {# item} other {# items}}\"");
        CliffDocument document = Cliff.Parse(text);
        ResxExportResult result = ResxExporter.Export(document);

        Dictionary<string, string> neutral = ReadValues(result.Files[0]);
        Assert.Equal(
            "{count, plural, one {# item} other {# items}}",
            neutral["demo.settings.video.resolution"]);
    }

    [Fact]
    public void Export_reports_validation_errors()
    {
        CliffDocument document = Cliff.Parse(Source.Replace("status: final", string.Empty));
        ResxExportResult result = ResxExporter.Export(document);

        Assert.True(result.HasErrors);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.RequiredField);
    }

    [Fact]
    public void ExportToDirectory_writes_the_resx_files()
    {
        CliffDocument document = Cliff.Parse(Source);
        string directory = Path.Combine(AppContext.BaseDirectory, $"resx-{Guid.NewGuid():N}");

        ResxExportResult result = ResxExporter.ExportToDirectory(document, directory, new ResxExportOptions
        {
            BaseName = "Settings"
        });

        Assert.Equal(2, result.Files.Count);
        Assert.True(File.Exists(Path.Combine(directory, "Settings.resx")));
        Assert.True(File.Exists(Path.Combine(directory, "Settings.zh-CN.resx")));
    }

    [Fact]
    public void ExportToDirectory_does_not_rewrite_an_identical_file()
    {
        CliffDocument document = Cliff.Parse(Source);
        string directory = Path.Combine(AppContext.BaseDirectory, $"resx-{Guid.NewGuid():N}");
        ResxExporter.ExportToDirectory(document, directory);
        string path = Path.Combine(directory, "settings.resx");
        DateTime firstWrite = File.GetLastWriteTimeUtc(path);

        Thread.Sleep(50);
        ResxExporter.ExportToDirectory(document, directory);

        Assert.Equal(firstWrite, File.GetLastWriteTimeUtc(path));
    }

    private static Dictionary<string, string> ReadValues(ResxFile file)
    {
        var document = XDocument.Parse(file.Content);
        return document.Root!
            .Elements("data")
            .ToDictionary(
                element => element.Attribute("name")!.Value,
                element => element.Element("value")!.Value,
                StringComparer.Ordinal);
    }

    private static string? ReadComment(ResxFile file, string key)
    {
        var document = XDocument.Parse(file.Content);
        return document.Root!
            .Elements("data")
            .Single(element => element.Attribute("name")!.Value == key)
            .Element("comment")
            ?.Value;
    }
}
