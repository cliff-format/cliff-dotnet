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
        CSharpGeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new CliffKeyGenerator().AsSourceGenerator() },
            additionalTexts: new AdditionalText[] { new TestAdditionalText("Localization/zh-CN/settings.cliff", Catalog) },
            parseOptions: new CSharpParseOptions(LanguageVersion.Preview),
            optionsProvider: new TestOptionsProvider(new Dictionary<string, string>
            {
                ["build_property.CliffI18nNamespace"] = "Demo.Generated",
                ["build_property.CliffI18nClassName"] = "Strings",
            }));

        CSharpCompilation compilation = CSharpCompilation.Create(
            "GeneratorTest",
            new[] { CSharpSyntaxTree.ParseText(string.Empty, new CSharpParseOptions(LanguageVersion.Preview)) },
            new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) });

        driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation output, out ImmutableArray<Diagnostic> diagnostics);

        Assert.Empty(diagnostics);
        string generated = string.Join("\n", output.SyntaxTrees.Select(tree => tree.ToString()));
        Assert.Contains("namespace Demo.Generated", generated);
        Assert.Contains("public static class Strings", generated);
        Assert.Contains("public const string DemoSettingsVideoResolution = \"demo.settings.video.resolution\";", generated);
        Assert.Contains("public static class Settings", generated);
        Assert.Contains("public static class Video", generated);
        Assert.Contains("public const string Resolution = \"demo.settings.video.resolution\";", generated);
    }
}
