namespace CliffFormat.Tests;

public sealed class CliffValidatorTests
{
    private const string Valid = """
        CLIFF 1.1
        namespace: demo
        clan: settings
        source-language: en-US
        target-language: zh-CN

        [video]
        type: label

        <resolution>
        source: "Resolution"
        target: "分辨率"
        status: final
        """;

    [Fact]
    public void Validate_accepts_a_conforming_document()
    {
        var diagnostics = Cliff.Validate(Valid);

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == CliffSeverity.Error);
    }

    [Fact]
    public void Validate_reports_a_missing_required_header_field()
    {
        var text = Valid.Replace("namespace: demo\n", string.Empty);
        var diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.RequiredField &&
            diagnostic.Message.Contains("namespace", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_reports_a_missing_status()
    {
        var text = Valid.Replace("status: final", string.Empty);
        var diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.RequiredField &&
            diagnostic.Message.Contains("status", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_reports_a_missing_type()
    {
        var text = Valid.Replace("type: label\n", string.Empty);
        var diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.RequiredField &&
            diagnostic.Message.Contains("type", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_reports_an_invalid_status_tag()
    {
        var text = Valid.Replace("status: final", "status: Final");
        var diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.InvalidTag &&
            diagnostic.Message.Contains("status", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_reports_a_target_required_by_status()
    {
        var text = Valid.Replace("target: \"分辨率\"\n", string.Empty).Replace("status: final", "status: reviewed");
        var diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.TargetRequired);
    }

    [Fact]
    public void Validate_warns_when_initial_status_has_a_target()
    {
        var text = Valid.Replace("status: final", "status: initial");
        var diagnostics = Cliff.Validate(text);

        var warning = Assert.Single(
            diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.StatusConsistency);
        Assert.Equal(CliffSeverity.Warning, warning.Severity);
        Assert.Equal("warning", warning.Category);
    }

    [Fact]
    public void Validate_reports_unbalanced_icu()
    {
        var text = Valid.Replace("source: \"Resolution\"", "source: \"{count, plural\"");
        var diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.IcuBraceBalance);
    }

    [Fact]
    public void Validate_reports_extensions_as_warnings_not_errors()
    {
        var text = Valid.Replace("type: label", "type: label\nx-note: \"raw\"");
        var diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic => diagnostic.Severity == CliffSeverity.Warning);
        Assert.False(diagnostics.HasErrors());
    }

    [Fact]
    public void Validate_restricts_glossary_types()
    {
        var text = Valid
            .Replace("target-language: zh-CN", "target-language: zh-CN\nvariant: glossary")
            .Replace("type: label", "type: sentence");
        var diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.InvalidTag);
    }

    [Fact]
    public void HasErrors_returns_false_for_warnings_only()
    {
        var diagnostics = new[] { CliffDiagnostic.Warning("test", "note") };

        Assert.False(diagnostics.HasErrors());
    }
}
