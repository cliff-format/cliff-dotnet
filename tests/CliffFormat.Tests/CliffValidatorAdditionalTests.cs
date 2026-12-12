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
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(
            Cliff.Parse(WidthSource),
            new CliffValidateOptions { CheckWidth = true });

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.Width &&
            diagnostic.Severity == CliffSeverity.Warning);
    }

    [Fact]
    public void CheckWidth_accepts_a_target_at_the_limit()
    {
        string text = WidthSource.Replace("max-width: 5", "max-width: 6");
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(
            Cliff.Parse(text),
            new CliffValidateOptions { CheckWidth = true });

        Assert.DoesNotContain(diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);
    }

    [Fact]
    public void CheckWidth_counts_an_emoji_zwj_sequence_as_one_glyph()
    {
        string text = WidthSource
            .Replace("max-width: 5", "max-width: 1")
            .Replace("分辨率", "👩‍💻");
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(
            Cliff.Parse(text),
            new CliffValidateOptions { CheckWidth = true });

        Assert.Contains(diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);

        IReadOnlyList<CliffDiagnostic> atLimit = Cliff.Validate(
            Cliff.Parse(text.Replace("max-width: 1", "max-width: 2")),
            new CliffValidateOptions { CheckWidth = true });
        Assert.DoesNotContain(atLimit,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);
    }

    [Fact]
    public void CheckWidth_counts_a_combining_mark_as_zero_cells()
    {
        string text = WidthSource.Replace("分辨率", "e\u0301");
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(
            Cliff.Parse(text),
            new CliffValidateOptions { CheckWidth = true });

        Assert.DoesNotContain(diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);
    }

    [Fact]
    public void CheckStyle_reports_identifier_and_terminator_warnings()
    {
        string text = string.Join('\n', "CLIFF 1.1", "namespace: Demo;", "clan: Style_Check,", "source-language: en-US",
            "target-language: zh-CN", "", "[Main];", "type: label", "", "<bad_id>", "source: \"Save\"",
            "target: \"保存\"", "status: final;");

        IReadOnlyList<CliffDiagnostic> withoutStyle = Cliff.Validate(Cliff.Parse(text));
        Assert.DoesNotContain(withoutStyle,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Style);

        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(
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
        CliffDocument document = Cliff.Parse(WidthSource.Replace("clan: width", "clan: wrong"));
        document.Path = "zh-CN/settings.cliff";

        CliffDiagnostic warning = Assert.Single(
            Cliff.Validate(document),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.LayoutMismatch);
        Assert.Equal(CliffSeverity.Warning, warning.Severity);

        CliffDiagnostic error = Assert.Single(
            Cliff.Validate(document, new CliffValidateOptions { CheckLayout = true }),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.LayoutMismatch);
        Assert.Equal(CliffSeverity.Error, error.Severity);
    }

    [Fact]
    public void CheckStyle_reports_an_equals_field_separator()
    {
        string text = WidthSource.Replace("source: \"Wide\"", "source = \"Wide\"");
        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(
            Cliff.Parse(text),
            new CliffValidateOptions { CheckStyle = true });

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.Style &&
            diagnostic.Message.Contains("field separator", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateProject_reports_cross_file_canonical_collisions()
    {
        CliffDocument first = Cliff.Parse(WidthSource);
        first.Path = "zh-CN/width.cliff";
        CliffDocument second = Cliff.Parse(WidthSource);
        second.Path = "zh-CN/copy.cliff";

        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.ValidateProject([first, second]);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.DuplicateCanonicalId &&
            diagnostic.Severity == CliffSeverity.Error);
    }

    [Fact]
    public void ValidateProject_allows_the_same_canonical_id_across_target_languages()
    {
        CliffDocument chinese = Cliff.Parse(WidthSource);
        chinese.Path = "zh-CN/width.cliff";
        CliffDocument japanese = Cliff.Parse(WidthSource.Replace("target-language: zh-CN", "target-language: ja-JP"));
        japanese.Path = "ja-JP/width.cliff";

        IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.ValidateProject([chinese, japanese]);

        Assert.DoesNotContain(diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.DuplicateCanonicalId);
    }
}
