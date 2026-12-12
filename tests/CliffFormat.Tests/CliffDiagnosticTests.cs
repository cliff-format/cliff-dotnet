namespace CliffFormat.Tests;

public sealed class CliffDiagnosticTests
{
    [Fact]
    public void Error_includes_the_source_location()
    {
        var diagnostic = CliffDiagnostic.Error(CliffDiagnosticCodes.Syntax, "Unexpected field.", 7, 3);

        Assert.Equal(CliffSeverity.Error, diagnostic.Severity);
        Assert.Equal("line 7, column 3: error cliff.syntax: Unexpected field.", diagnostic.ToString());
    }

    [Fact]
    public void Warning_without_a_location_omits_the_prefix()
    {
        var diagnostic = CliffDiagnostic.Warning(CliffDiagnosticCodes.Style, "Prefer PascalCase.");

        Assert.Equal("warning cliff.style: Prefer PascalCase.", diagnostic.ToString());
    }

    [Theory]
    [InlineData(CliffDiagnosticCodes.Syntax, CliffSeverity.Error, "syntax")]
    [InlineData(CliffDiagnosticCodes.InvalidTag, CliffSeverity.Error, "vocabulary")]
    [InlineData(CliffDiagnosticCodes.InvalidName, CliffSeverity.Error, "id")]
    [InlineData(CliffDiagnosticCodes.RequiredField, CliffSeverity.Error, "semantic")]
    [InlineData(CliffDiagnosticCodes.Width, CliffSeverity.Warning, "warning")]
    [InlineData(CliffDiagnosticCodes.Style, CliffSeverity.Warning, "style")]
    [InlineData(CliffDiagnosticCodes.UnknownField, CliffSeverity.Warning, "extension")]
    public void Category_uses_the_shared_diagnostic_vocabulary(
        string code,
        CliffSeverity severity,
        string expected)
    {
        var diagnostic = new CliffDiagnostic(severity, code, "message");

        Assert.Equal(expected, diagnostic.Category);
    }

    [Fact]
    public void Exception_category_matches_the_diagnostic_category()
    {
        CliffFormatException duplicate = Assert.Throws<CliffFormatException>(() => Cliff.Parse(
            "CLIFF 1.1\nnamespace: demo\nclan: s\nsource-language: en-US\ntarget-language: zh-CN\n" +
            "[main]\n\n<a>\nsource: \"A\"\nsource: \"B\"\nstatus: initial\ntype: label\n"));
        Assert.Equal("semantic", duplicate.Category);

        CliffFormatException name = Assert.Throws<CliffFormatException>(() => Cliff.Parse(
            "CLIFF 1.1\nnamespace: demo\nclan: s\nsource-language: en-US\ntarget-language: zh-CN\n" +
            "[main]\n\n<a.b>\nsource: \"A\"\nstatus: initial\ntype: label\n"));
        Assert.Equal("id", name.Category);
    }
}
