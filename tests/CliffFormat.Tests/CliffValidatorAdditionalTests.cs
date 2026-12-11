namespace CliffFormat.Tests;

public sealed class CliffValidatorAdditionalTests
{
    private const string WidthSource = """
        CLIFF 1.1
        namespace: demo
        clan: width
        source-language: en-US
        target-language: zh-CN

        [main]
        type: label
        max-width: 5

        <wide>
        source: "Wide"
        target: "分辨率"
        status: final
        """;

    [Fact]
    public void CheckWidth_reports_a_target_wider_than_max_width()
    {
        var diagnostics = Cliff.Validate(
            Cliff.Parse(WidthSource),
            new CliffValidateOptions { CheckWidth = true });

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.Width &&
            diagnostic.Severity == CliffSeverity.Warning);
    }

    [Fact]
    public void CheckWidth_accepts_a_target_at_the_limit()
    {
        var text = WidthSource.Replace("max-width: 5", "max-width: 6");
        var diagnostics = Cliff.Validate(
            Cliff.Parse(text),
            new CliffValidateOptions { CheckWidth = true });

        Assert.DoesNotContain(diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);
    }

    [Fact]
    public void CheckWidth_counts_an_emoji_zwj_sequence_as_one_glyph()
    {
        var text = WidthSource
            .Replace("max-width: 5", "max-width: 1")
            .Replace("分辨率", "👩‍💻");
        var diagnostics = Cliff.Validate(
            Cliff.Parse(text),
            new CliffValidateOptions { CheckWidth = true });

        Assert.Contains(diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);

        var atLimit = Cliff.Validate(
            Cliff.Parse(text.Replace("max-width: 1", "max-width: 2")),
            new CliffValidateOptions { CheckWidth = true });
        Assert.DoesNotContain(atLimit,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);
    }

    [Fact]
    public void CheckWidth_counts_a_combining_mark_as_zero_cells()
    {
        var text = WidthSource.Replace("分辨率", "e\u0301");
        var diagnostics = Cliff.Validate(
            Cliff.Parse(text),
            new CliffValidateOptions { CheckWidth = true });

        Assert.DoesNotContain(diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);
    }

    [Fact]
    public void CheckStyle_reports_identifier_and_terminator_warnings()
    {
        var text = string.Join('\n',
        [
            "CLIFF 1.1",
            "namespace: Demo;",
            "clan: Style_Check,",
            "source-language: en-US",
            "target-language: zh-CN",
            "",
            "[Main];",
            "type: label",
            "",
            "<bad_id>",
            "source: \"Save\"",
            "target: \"保存\"",
            "status: final;",
        ]);

        var withoutStyle = Cliff.Validate(Cliff.Parse(text));
        Assert.DoesNotContain(withoutStyle,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Style);

        var diagnostics = Cliff.Validate(
            Cliff.Parse(text),
            new CliffValidateOptions { CheckStyle = true });

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.Style &&
            diagnostic.Message.Contains("clan", StringComparison.Ordinal));
        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.Style &&
            diagnostic.Message.Contains("terminator", StringComparison.Ordinal));
        Assert.False(diagnostics.HasErrors());
    }

    [Fact]
    public void Layout_mismatch_is_a_warning_by_default_and_an_error_when_enabled()
    {
        var document = Cliff.Parse(WidthSource.Replace("clan: width", "clan: wrong"));
        document.Path = "zh-CN/settings.cliff";

        var warning = Assert.Single(
            Cliff.Validate(document),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.LayoutMismatch);
        Assert.Equal(CliffSeverity.Warning, warning.Severity);

        var error = Assert.Single(
            Cliff.Validate(document, new CliffValidateOptions { CheckLayout = true }),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.LayoutMismatch);
        Assert.Equal(CliffSeverity.Error, error.Severity);
    }

    [Fact]
    public void CheckStyle_reports_an_equals_field_separator()
    {
        var text = WidthSource.Replace("source: \"Wide\"", "source = \"Wide\"");
        var diagnostics = Cliff.Validate(
            Cliff.Parse(text),
            new CliffValidateOptions { CheckStyle = true });

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.Style &&
            diagnostic.Message.Contains("field separator", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateProject_reports_cross_file_canonical_collisions()
    {
        var first = Cliff.Parse(WidthSource);
        first.Path = "zh-CN/width.cliff";
        var second = Cliff.Parse(WidthSource);
        second.Path = "zh-CN/copy.cliff";

        var diagnostics = Cliff.ValidateProject([first, second]);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.DuplicateCanonicalId &&
            diagnostic.Severity == CliffSeverity.Error);
    }

    [Fact]
    public void ValidateProject_allows_the_same_canonical_id_across_target_languages()
    {
        var chinese = Cliff.Parse(WidthSource);
        chinese.Path = "zh-CN/width.cliff";
        var japanese = Cliff.Parse(WidthSource.Replace("target-language: zh-CN", "target-language: ja-JP"));
        japanese.Path = "ja-JP/width.cliff";

        var diagnostics = Cliff.ValidateProject([chinese, japanese]);

        Assert.DoesNotContain(diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.DuplicateCanonicalId);
    }
}
