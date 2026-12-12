using System.Collections.Immutable;
using CliffFormat.I18n.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CliffFormat.I18n.Tests;

public sealed class GeneratorTests
{
    private const string Catalog = """
                                   CLIFF 1.1
                                   namespace: demo
                                   clan: settings
                                   source-language: en-US
                                   target-language: zh-CN

                                   [video]
                                   type: noun

                                   <resolution>
                                   source: "Resolution"
                                   target: "分辨率"
                                   status: translated
                                   """;

    [Fact]
    public void GeneratesFlatAndNestedKeys()
    {
        var driver = CSharpGeneratorDriver.Create(
            new[] { new CliffKeyGenerator().AsSourceGenerator() },
            new AdditionalText[] { new TestAdditionalText("Localization/zh-CN/settings.cliff", Catalog) },
            new CSharpParseOptions(LanguageVersion.Preview),
            new TestOptionsProvider(new Dictionary<string, string>
            {
                ["build_property.CliffI18nNamespace"] = "Demo.Generated",
                ["build_property.CliffI18nClassName"] = "Strings"
            }));

        var compilation = CSharpCompilation.Create(
            "GeneratorTest",
            new[] { CSharpSyntaxTree.ParseText(string.Empty, new CSharpParseOptions(LanguageVersion.Preview)) },
            new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) });

        driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation output,
            out ImmutableArray<Diagnostic> diagnostics);

        Assert.Empty(diagnostics);
        string generated = string.Join("\n", output.SyntaxTrees.Select(tree => tree.ToString()));
        Assert.Contains("namespace Demo.Generated", generated);
        Assert.Contains("public static class Strings", generated);
        Assert.Contains("public const string DemoSettingsVideoResolution = \"demo.settings.video.resolution\";",
            generated);
        Assert.Contains("public static class Settings", generated);
        Assert.Contains("public static class Video", generated);
        Assert.Contains("public const string Resolution = \"demo.settings.video.resolution\";", generated);
    }

    [Fact]
    public void GeneratesResourceManagerAccessors()
    {
        var driver = CSharpGeneratorDriver.Create(
            new[] { new CliffKeyGenerator().AsSourceGenerator() },
            new AdditionalText[] { new TestAdditionalText("Localization/zh-CN/settings.cliff", Catalog) },
            new CSharpParseOptions(LanguageVersion.Preview),
            new TestOptionsProvider(new Dictionary<string, string>
            {
                ["build_property.CliffI18nNamespace"] = "Demo.Localization",
                ["build_property.CliffI18nClassName"] = "CliffResources",
                ["build_property.CliffI18nAccessorStyle"] = "resources",
                ["build_property.CliffI18nResourceBaseName"] = "Demo.Resources.{clan}",
                ["build_property.CliffI18nAccessibility"] = "internal"
            }));

        var compilation = CSharpCompilation.Create(
            "GeneratorTest",
            new[] { CSharpSyntaxTree.ParseText(string.Empty, new CSharpParseOptions(LanguageVersion.Preview)) },
            new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) });

        driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation output,
            out ImmutableArray<Diagnostic> diagnostics);

        Assert.Empty(diagnostics);
        string generated = string.Join("\n", output.SyntaxTrees.Select(tree => tree.ToString()));
        Assert.Contains("namespace Demo.Localization", generated);
        Assert.Contains("internal static class CliffResources", generated);
        Assert.Contains("public static global::System.Globalization.CultureInfo? Culture { get; set; }", generated);
        Assert.Contains("internal static class Settings", generated);
        Assert.Contains(
            "new global::System.Resources.ResourceManager(\"Demo.Resources.settings\", typeof(global::Demo.Localization.CliffResources).Assembly)",
            generated);
        Assert.Contains("public static class Video", generated);
        Assert.Contains("public static string Resolution => __GetString(\"demo.settings.video.resolution\");",
            generated);
        Assert.Contains("MissingManifestResourceException", generated);
    }

    [Fact]
    public void ReportsAMissingResourceBaseName()
    {
        var driver = CSharpGeneratorDriver.Create(
            new[] { new CliffKeyGenerator().AsSourceGenerator() },
            new AdditionalText[] { new TestAdditionalText("Localization/zh-CN/settings.cliff", Catalog) },
            new CSharpParseOptions(LanguageVersion.Preview),
            new TestOptionsProvider(new Dictionary<string, string>
            {
                ["build_property.CliffI18nAccessorStyle"] = "resources"
            }));

        var compilation = CSharpCompilation.Create(
            "GeneratorTest",
            new[] { CSharpSyntaxTree.ParseText(string.Empty, new CSharpParseOptions(LanguageVersion.Preview)) },
            new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) });

        driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out ImmutableArray<Diagnostic> diagnostics);

        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "CLF2002");
    }

    [Fact]
    public void ReportsCollidingResourceBaseNames()
    {
        const string other = """
                             CLIFF 1.1
                             namespace: demo
                             clan: items
                             source-language: en-US
                             target-language: zh-CN

                             [list]
                             type: label

                             <title>
                             source: "Title"
                             target: "标题"
                             status: translated
                             """;
        var driver = CSharpGeneratorDriver.Create(
            new[] { new CliffKeyGenerator().AsSourceGenerator() },
            new AdditionalText[]
            {
                new TestAdditionalText("Localization/zh-CN/settings.cliff", Catalog),
                new TestAdditionalText("Localization/zh-CN/items.cliff", other)
            },
            new CSharpParseOptions(LanguageVersion.Preview),
            new TestOptionsProvider(new Dictionary<string, string>
            {
                ["build_property.CliffI18nAccessorStyle"] = "resources",
                ["build_property.CliffI18nResourceBaseName"] = "Demo.Resources"
            }));

        var compilation = CSharpCompilation.Create(
            "GeneratorTest",
            new[] { CSharpSyntaxTree.ParseText(string.Empty, new CSharpParseOptions(LanguageVersion.Preview)) },
            new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) });

        driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out ImmutableArray<Diagnostic> diagnostics);

        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "CLF2003");
    }
}
