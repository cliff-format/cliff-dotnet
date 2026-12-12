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
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(Valid);

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == CliffSeverity.Error);
    }

    [Fact]
    public void Validate_reports_a_missing_required_header_field()
    {
        string text = Valid.Replace("namespace: demo\n", string.Empty);
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.RequiredField &&
            diagnostic.Message.Contains("namespace", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_reports_a_missing_status()
    {
        string text = Valid.Replace("status: final", string.Empty);
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.RequiredField &&
            diagnostic.Message.Contains("status", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_reports_a_missing_type()
    {
        string text = Valid.Replace("type: label\n", string.Empty);
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.RequiredField &&
            diagnostic.Message.Contains("type", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_reports_an_invalid_status_tag()
    {
        string text = Valid.Replace("status: final", "status: Final");
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.InvalidTag &&
            diagnostic.Message.Contains("status", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_reports_a_target_required_by_status()
    {
        string text = Valid.Replace("target: \"分辨率\"\n", string.Empty).Replace("status: final", "status: reviewed");
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.TargetRequired);
    }

    [Fact]
    public void Validate_warns_when_initial_status_has_a_target()
    {
        string text = Valid.Replace("status: final", "status: initial");
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(text);

        CliffDiagnostic warning = Assert.Single(
            diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.StatusConsistency);
        Assert.Equal(CliffSeverity.Warning, warning.Severity);
        Assert.Equal("warning", warning.Category);
    }

    [Fact]
    public void Validate_reports_unbalanced_icu()
    {
        string text = Valid.Replace("source: \"Resolution\"", "source: \"{count, plural\"");
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.IcuBraceBalance);
    }

    [Fact]
    public void Validate_reports_extensions_as_warnings_not_errors()
    {
        string text = Valid.Replace("type: label", "type: label\nx-note: \"raw\"");
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic => diagnostic.Severity == CliffSeverity.Warning);
        Assert.False(diagnostics.HasErrors());
    }

    [Fact]
    public void Validate_restricts_glossary_types()
    {
        string text = Valid
            .Replace("target-language: zh-CN", "target-language: zh-CN\nvariant: glossary")
            .Replace("type: label", "type: sentence");
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.InvalidTag);
    }

    [Fact]
    public void HasErrors_returns_false_for_warnings_only()
    {
        CliffDiagnostic[] diagnostics = new[] { CliffDiagnostic.Warning("test", "note") };

        Assert.False(diagnostics.HasErrors());
    }
}
