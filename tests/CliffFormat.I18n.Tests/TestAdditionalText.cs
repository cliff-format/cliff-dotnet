using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace CliffFormat.I18n.Tests;

internal sealed class TestAdditionalText : AdditionalText
{
    private readonly string _text;

    public TestAdditionalText(string path, string text)
    {
        Path = path;
        _text = text;
    }

    public override string Path { get; }

    public override SourceText GetText(CancellationToken cancellationToken = default)
    {
        return SourceText.From(_text, Encoding.UTF8);
    }
}

internal sealed class TestAnalyzerConfigOptions : AnalyzerConfigOptions
{
    private readonly Dictionary<string, string> _values;

    public TestAnalyzerConfigOptions(Dictionary<string, string>? values = null)
    {
        _values = values ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    public override bool TryGetValue(string key, out string value)
    {
        return _values.TryGetValue(key, out value!);
    }

    public override IEnumerable<string> Keys => _values.Keys;
}

internal sealed class TestOptionsProvider : AnalyzerConfigOptionsProvider
{
    public TestOptionsProvider(Dictionary<string, string>? values = null)
    {
        GlobalOptions = new TestAnalyzerConfigOptions(values);
    }

    public override AnalyzerConfigOptions GlobalOptions { get; }

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
    {
        return GlobalOptions;
    }

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
    {
        return GlobalOptions;
    }
}
