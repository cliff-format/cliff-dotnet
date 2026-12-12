using System.Xml.Linq;
using CliffFormat.Converters;

namespace CliffFormat.Tests;

public sealed class ResxImporterTests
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
                                  source: "Resolution"
                                  target: "分辨率"
                                  status: final
                                  context: "Toggle label"
                                  reference: ["src/ui.cpp:12"]
                                  """;

    [Fact]
    public void Import_round_trips_exported_resx()
    {
        CliffDocument document = Cliff.Parse(Source);
        ResxExportResult exported = ResxExporter.Export(document);

        ResxImportResult result = ResxImporter.Import(
            exported.Files[0].Content,
            exported.Files[1].Content,
            new ResxImportOptions
            {
                Namespace = "demo",
                Clan = "settings",
                SourceLanguage = "en-US",
                TargetLanguage = "zh-CN",
                Type = "sentence"
            });

        Assert.False(result.HasErrors);
        Assert.Equal("demo", result.Document.Header.Namespace);
        Assert.Equal("settings", result.Document.Header.Clan);
        Assert.Equal("zh-CN", result.Document.Header.TargetLanguage);

        CliffGroup group = Assert.Single(result.Document.Groups);
        Assert.Equal("video", group.Path);
        CliffEntry entry = Assert.Single(group.Entries);
        Assert.Equal("resolution", entry.Id);
        Assert.Equal("Resolution", entry.Source);
        Assert.Equal("分辨率", entry.Target);
        Assert.Equal("final", entry.Status);
        Assert.Equal("label", entry.Type);
        Assert.Equal("Toggle label", entry.Context);
        Assert.Equal(12, entry.MaxWidth);
        Assert.Equal(["src/ui.cpp:12"], entry.References);

        Assert.DoesNotContain(
            Cliff.Validate(result.Document),
            diagnostic => diagnostic.Severity == CliffSeverity.Error);
    }

    [Fact]
    public void Import_without_a_target_uses_initial_status()
    {
        CliffDocument document = Cliff.Parse(Source);
        ResxExportResult exported = ResxExporter.Export(document);

        ResxImportResult result = ResxImporter.Import(
            exported.Files[0].Content,
            options: new ResxImportOptions
            {
                Namespace = "demo",
                Clan = "settings",
                SourceLanguage = "en-US",
                TargetLanguage = "zh-CN"
            });

        CliffEntry entry = result.Document.Groups[0].Entries[0];
        Assert.Null(entry.Target);
        Assert.Equal("initial", entry.Status);
    }

    [Fact]
    public void Import_normalizes_invalid_keys()
    {
        string resx = Resx(("Hello World", "你好", null));

        ResxImportResult result = ResxImporter.Import(
            resx,
            options: new ResxImportOptions
            {
                TargetLanguage = "zh-CN",
                KeyStyle = ResxKeyStyle.EntryId,
                Type = "label"
            });

        CliffEntry entry = result.Document.Groups[0].Entries[0];
        Assert.Equal("Hello-World", entry.Id);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.InvalidName);
    }

    [Fact]
    public void Import_reports_target_only_keys()
    {
        string neutral = Resx(("a", "A", null));
        string target = Resx(("a", "甲", null), ("b", "乙", null));

        ResxImportResult result = ResxImporter.Import(
            neutral,
            target,
            new ResxImportOptions
            {
                TargetLanguage = "zh-CN",
                KeyStyle = ResxKeyStyle.EntryId
            });

        Assert.Single(result.Document.Groups[0].Entries);
        Assert.Contains(result.Diagnostics, diagnostic =>
            diagnostic.Message.Contains("no neutral value", StringComparison.Ordinal));
    }

    [Fact]
    public void ImportFiles_infers_the_target_culture_from_the_file_name()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, $"resx-import-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        string neutralPath = Path.Combine(directory, "Settings.resx");
        string targetPath = Path.Combine(directory, "Settings.zh-CN.resx");
        File.WriteAllText(neutralPath, Resx(("hello", "Hello", null)));
        File.WriteAllText(targetPath, Resx(("hello", "你好", null)));

        ResxImportResult result = ResxImporter.ImportFiles(
            neutralPath,
            targetPath,
            new ResxImportOptions
            {
                Namespace = "demo",
                Clan = "settings",
                SourceLanguage = "en-US",
                KeyStyle = ResxKeyStyle.EntryId,
                Type = "label"
            });

        Assert.Equal("zh-CN", result.Document.Header.TargetLanguage);
        Assert.Equal("你好", result.Document.Groups[0].Entries[0].Target);
    }

    [Fact]
    public void Import_rejects_duplicate_keys()
    {
        string resx = Resx(("a", "A", null), ("a", "B", null));

        Assert.Throws<InvalidOperationException>(() => ResxImporter.Import(
            resx,
            options: new ResxImportOptions { TargetLanguage = "zh-CN" }));
    }

    [Fact]
    public void Import_round_trips_metadata_that_contains_semicolons_and_colons()
    {
        const string text = """
                            CLIFF 1.1
                            namespace: demo
                            clan: settings
                            source-language: en-US
                            target-language: zh-CN

                            [video]
                            type: label

                            <brightness>
                            source: "Brightness; status: final; type: noun"
                            target: "亮度"
                            status: reviewed
                            context: "A; context: injected; reference: [\"evil\"]"
                            reference: ["a \"quoted\" path; with semicolon"]
                            reviewer: "rev; iewer"
                            """;

        CliffDocument document = Cliff.Parse(text);
        ResxExportResult exported = ResxExporter.Export(document);
        ResxImportResult result = ResxImporter.Import(
            exported.Files[0].Content,
            exported.Files[1].Content,
            new ResxImportOptions
            {
                Namespace = "demo",
                Clan = "settings",
                SourceLanguage = "en-US",
                TargetLanguage = "zh-CN"
            });

        CliffEntry entry = Assert.Single(result.Document.Groups[0].Entries);
        Assert.Equal("Brightness; status: final; type: noun", entry.Source);
        Assert.Equal("亮度", entry.Target);
        Assert.Equal("reviewed", entry.Status);
        Assert.Equal("label", entry.Type);
        Assert.Equal("A; context: injected; reference: [\"evil\"]", entry.Context);
        Assert.Equal("rev; iewer", entry.Reviewer);
        Assert.Equal(["a \"quoted\" path; with semicolon"], entry.References);
    }

    [Fact]
    public void Import_reads_a_legacy_unescaped_comment()
    {
        string resx = Resx(("hello", "Hello", "type: label; status: final; context: plain context"));

        ResxImportResult result = ResxImporter.Import(
            resx,
            options: new ResxImportOptions
            {
                TargetLanguage = "zh-CN",
                KeyStyle = ResxKeyStyle.EntryId,
                Type = "sentence"
            });

        CliffEntry entry = result.Document.Groups[0].Entries[0];
        Assert.Equal("label", entry.Type);
        Assert.Equal("initial", entry.Status);
        Assert.Equal("plain context", entry.Context);
    }

    private static string Resx(params (string Name, string Value, string? Comment)[] entries)
    {
        var root = new XElement("root");
        foreach ((string Name, string Value, string? Comment) entry in entries)
        {
            var data = new XElement("data",
                new XAttribute("name", entry.Name),
                new XAttribute(XNamespace.Xml + "space", "preserve"),
                new XElement("value", entry.Value));
            if (entry.Comment is not null)
            {
                data.Add(new XElement("comment", entry.Comment));
            }

            root.Add(data);
        }

        return new XDocument(new XDeclaration("1.0", "utf-8", null), root).ToString();
    }
}
