using System.Text.Json;
using CliffFormat.Generators;

namespace CliffFormat.Tests;

public sealed class CatalogGeneratorTests
{
    private static CliffTranslationSet Set()
    {
        var documents = new[]
        {
            Document("en-US", "Save", "Save"),
            Document("zh-CN", "Save", "保存"),
            Document("ja-JP", "Save", "保存"),
        };
        return CliffTranslationSet.Create(documents);
    }

    [Fact]
    public void CSharp_generator_emits_constants_cultures_and_get()
    {
        var file = CSharpCatalogGenerator.Generate(Set(), new CatalogGenerationOptions
        {
            Namespace = "Demo.Generated",
            ClassName = "Strings",
        });

        Assert.Equal("CliffCatalog.g.cs", file.FileName);
        Assert.Contains("namespace Demo.Generated", file.Content, StringComparison.Ordinal);
        Assert.Contains("public const string KeyDemoNoticesMissingSave", file.Content, StringComparison.Ordinal);
        Assert.Contains("public static string Get", file.Content, StringComparison.Ordinal);
        Assert.Contains("\"zh-CN\"", file.Content, StringComparison.Ordinal);
        Assert.Contains("保存", file.Content, StringComparison.Ordinal);
    }

    [Fact]
    public void Json_generator_emits_culture_maps()
    {
        var file = JsonCatalogGenerator.Generate(Set());

        using var json = JsonDocument.Parse(file.Content);
        var cultures = json.RootElement.GetProperty("cultures");
        Assert.Equal("Save", cultures.GetProperty("en-US")
            .GetProperty("demo.notices.missing.save").GetString());
        Assert.Equal("保存", cultures.GetProperty("zh-CN")
            .GetProperty("demo.notices.missing.save").GetString());
    }

    [Fact]
    public void Generators_emit_lf_only_output()
    {
        var csharp = CSharpCatalogGenerator.Generate(Set(), new CatalogGenerationOptions
        {
            Namespace = "Demo.Generated",
        });
        var json = JsonCatalogGenerator.Generate(Set(), new JsonCatalogOptions
        {
            Indented = true,
        });

        Assert.DoesNotContain('\r', csharp.Content);
        Assert.DoesNotContain('\r', json.Content);
    }

    [Fact]
    public void Nested_generator_exposes_group_accessors()
    {
        var file = CSharpCatalogGenerator.Generate(Set(), new CatalogGenerationOptions
        {
            Namespace = "Demo.Generated",
            ClassName = "Strings",
            Nested = true,
            GenerateConstants = false,
        });

        Assert.Contains("public static class Missing", file.Content, StringComparison.Ordinal);
        Assert.Contains("public const string SaveKey = \"demo.notices.missing.save\";", file.Content, StringComparison.Ordinal);
        Assert.Contains("public static string Save(string culture) => Get(SaveKey, culture);", file.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("public const string KeyDemo", file.Content, StringComparison.Ordinal);
    }

    [Fact]
    public void Nested_generator_prefixes_the_clan_when_the_set_has_several()
    {
        var documents = new[]
        {
            Document("en-US", "Save", "Save"),
            Document("en-US", "Load", "Load", clan: "other"),
        };
        var file = CSharpCatalogGenerator.Generate(CliffTranslationSet.Create(documents), new CatalogGenerationOptions
        {
            ClassName = "Strings",
            Nested = true,
            GenerateConstants = false,
        });

        Assert.Contains("public static class Notices", file.Content, StringComparison.Ordinal);
        Assert.Contains("public static class Other", file.Content, StringComparison.Ordinal);
    }

    private static CliffDocument Document(
        string targetLanguage,
        string source,
        string target,
        string clan = "notices")
    {
        var text = string.Join('\n',
        [
            "CLIFF 1.1",
            "namespace: demo",
            $"clan: {clan}",
            "source-language: en-US",
            $"target-language: {targetLanguage}",
            "",
            "[missing]",
            "type: label",
            "",
            "<save>",
            $"source: \"{source}\"",
            $"target: \"{target}\"",
            "status: final",
        ]);

        return Cliff.Parse(text);
    }
}
