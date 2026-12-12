using System.Collections.Immutable;
using CliffFormat.I18n.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CliffFormat.I18n.Tests;

public sealed class AnalyzerTests
{
    private const string Catalog = """
                                   CLIFF 1.1
                                   namespace: demo
                                   clan: settings
                                   source-language: en-US
                                   target-language: en-US

                                   [video]

                                   <resolution>
                                   source: "Resolution"
                                   status: translated
                                   """;

    [Fact]
    public async Task ReportsUnknownStringKeys()
    {
        const string source = """
                              using CliffFormat.I18n;

                              public sealed class Consumer
                              {
                                  public void Render(CliffScope scope)
                                  {
                                      _ = scope["demo.settings.video.resolution"];
                                      _ = scope["missing.key"];
                                  }
                              }
                              """;

        var compilation = CSharpCompilation.Create(
            "AnalyzerTest",
            new[] { CSharpSyntaxTree.ParseText(source) },
            new[]
            {
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(CliffI18n).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(Cliff).Assembly.Location)
            },
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var options = new AnalyzerOptions(ImmutableArray.Create<AdditionalText>(
            new TestAdditionalText("Localization/en-US/settings.cliff", Catalog)));

        CompilationWithAnalyzers withAnalyzers = compilation.WithAnalyzers(
            ImmutableArray.Create<DiagnosticAnalyzer>(new CliffKeyAnalyzer()),
            options);

        ImmutableArray<Diagnostic> diagnostics = await withAnalyzers.GetAnalyzerDiagnosticsAsync();

        Assert.Contains(diagnostics,
            diagnostic => diagnostic.Id == "CLF1001" &&
                          diagnostic.GetMessage().Contains("missing.key", StringComparison.Ordinal));
        Assert.DoesNotContain(diagnostics,
            diagnostic => diagnostic.Id == "CLF1001" &&
                          diagnostic.GetMessage().Contains("resolution", StringComparison.Ordinal));
    }
}
