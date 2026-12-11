namespace CliffFormat.Tests;

public sealed class CliffSpecCoverageTests
{
    private const string BaseDocument = """
        CLIFF 1.1
        namespace: demo
        clan: settings
        source-language: en-US
        target-language: zh-CN

        [video]
        type: label

        <fullscreen>
        source: "Fullscreen"
        target: "全屏"
        status: final
        """;

    [Fact]
    public void Parse_rejects_an_unpaired_high_surrogate_anywhere_in_the_document()
    {
        var text = BaseDocument.Replace("[video]", "# \uD800\n\n[video]");

        var exception = Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
        Assert.Equal(CliffDiagnosticCodes.InvalidString, exception.Code);
        Assert.NotNull(exception.Line);
    }

    [Fact]
    public void Parse_rejects_an_unpaired_low_surrogate_anywhere_in_the_document()
    {
        var text = BaseDocument.Replace("clan: settings", "clan: sett\uDC00ings");

        var exception = Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
        Assert.Equal(CliffDiagnosticCodes.InvalidString, exception.Code);
    }

    [Fact]
    public void The_string_limit_applies_to_the_concatenated_value()
    {
        var text = BaseDocument.Replace(
            "clan: settings",
            "clan: settings\ninfo: \"abcd\"\n  \"efgh\"");

        var exception = Assert.Throws<CliffFormatException>(() =>
            Cliff.Parse(text, new CliffParseOptions { MaxStringLength = 6 }));
        Assert.Equal(CliffDiagnosticCodes.LimitExceeded, exception.Code);
        Assert.Contains("exceeds the limit of 6", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_string_limit_applies_to_a_list_item()
    {
        var text = BaseDocument.Replace(
            "status: final",
            "status: final\nreference: [\"a-reference-that-is-long\"]");

        var exception = Assert.Throws<CliffFormatException>(() =>
            Cliff.Parse(text, new CliffParseOptions { MaxStringLength = 6 }));
        Assert.Equal(CliffDiagnosticCodes.LimitExceeded, exception.Code);
    }

    [Fact]
    public void The_list_limit_applies_across_continuation_lines()
    {
        var text = BaseDocument.Replace(
            "clan: settings",
            "clan: settings\ndependency: [\"a.cliff\", \"b.cliff\"]\n              [\"c.cliff\", \"d.cliff\"]");

        var exception = Assert.Throws<CliffFormatException>(() =>
            Cliff.Parse(text, new CliffParseOptions { MaxListItems = 3 }));
        Assert.Equal(CliffDiagnosticCodes.LimitExceeded, exception.Code);
        Assert.Contains("4 items in total", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_list_limit_applies_to_a_repeated_tolerant_field()
    {
        var text = BaseDocument.Replace(
            "type: label",
            "type: label\nemotion: [neutral]\nemotion: [calm]");

        var exception = Assert.Throws<CliffFormatException>(() =>
            Cliff.ParseTolerant(text, new CliffParseOptions { MaxListItems = 1 }));
        Assert.Equal(CliffDiagnosticCodes.LimitExceeded, exception.Code);
    }

    [Fact]
    public void Tolerant_mode_rejects_an_empty_emotion_list()
    {
        var text = BaseDocument.Replace("type: label", "type: label\nemotion: []");

        var exception = Assert.Throws<CliffFormatException>(() => Cliff.ParseTolerant(text));
        Assert.Contains("emotion", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Tolerant_mode_rejects_a_quoted_group_path()
    {
        var text = BaseDocument.Replace("[video]", "[\"video\"]");

        Assert.Throws<CliffFormatException>(() => Cliff.ParseTolerant(text));
    }

    [Fact]
    public void Tolerant_mode_normalizes_an_empty_entry_id()
    {
        var text = BaseDocument.Replace("<fullscreen>", "<>");

        var document = Cliff.ParseTolerant(text);

        Assert.Equal("entry", document.Groups[0].Entries[0].Id);
        Assert.Contains(document.Repairs, repair => repair.Category == "name-normalized");
    }

    [Fact]
    public void Tolerant_mode_accepts_a_quoted_list_continuation()
    {
        var text = BaseDocument.Replace(
            "clan: settings",
            "clan: settings\ndependency: [\"a.cliff\"]\n              [\"b.cliff\"]");

        var document = Cliff.ParseTolerant(text);

        Assert.Equal(["a.cliff", "b.cliff"], document.Header.Dependencies);
    }

    [Fact]
    public void Tolerant_mode_normalizes_an_empty_group_path()
    {
        var text = BaseDocument.Replace("[video]", "[]");

        var document = Cliff.ParseTolerant(text);

        Assert.Equal("group", document.Groups[0].Path);
        Assert.Contains(document.Repairs, repair => repair.Category == "name-normalized");
    }

    [Fact]
    public void Tolerant_mode_reports_one_normalization_per_entry_id()
    {
        var text = BaseDocument.Replace("<fullscreen>", "<Save & Load>");
        var document = Cliff.ParseTolerant(text);

        Assert.Equal("Save-Load", document.Groups[0].Entries[0].Id);
        Assert.Single(document.Repairs, repair => repair.Category == "name-normalized");
    }

    [Fact]
    public void Tolerant_mode_concatenates_a_repeated_string_after_an_empty_value()
    {
        var text = BaseDocument.Replace(
            "clan: settings",
            "clan: settings\ntitle: \"\"\ntitle: \"Second\"");

        var document = Cliff.ParseTolerant(text);

        Assert.Equal("Second", document.Header.Title);
        Assert.Contains(document.Repairs, repair => repair.Category == "field-repeat");
    }

    [Fact]
    public void Duplicate_entry_ids_report_both_canonical_ids()
    {
        var text = """
            CLIFF 1.1
            namespace: demo
            clan: settings
            source-language: en-US
            target-language: zh-CN

            [a]
            type: label

            <same>
            source: "One"
            status: initial

            [b]
            type: label

            <same>
            source: "Two"
            status: initial
            """;

        var duplicates = Cliff.Validate(text)
            .Where(diagnostic => diagnostic.Code == CliffDiagnosticCodes.DuplicateEntryId)
            .ToList();

        var duplicate = Assert.Single(duplicates);
        Assert.Contains("line 10", duplicate.Message, StringComparison.Ordinal);
        Assert.Contains("line 17", duplicate.Message, StringComparison.Ordinal);
        Assert.All(duplicates, diagnostic =>
        {
            Assert.Contains("demo.settings.a.same", diagnostic.Message, StringComparison.Ordinal);
            Assert.Contains("demo.settings.b.same", diagnostic.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Icu_brace_checks_cover_every_string_bearing_field()
    {
        var text = BaseDocument
            .Replace("clan: settings", "clan: settings\nversion: \"broken {\"\ndependency: [\"broken {\"]")
            .Replace("status: final", "status: final\nreference: [\"broken {\"]\nx-note: \"broken {\"");

        var icu = Cliff.Validate(text)
            .Where(diagnostic => diagnostic.Code == CliffDiagnosticCodes.IcuBraceBalance)
            .ToList();

        Assert.Equal(4, icu.Count);
    }

    [Fact]
    public void Tolerant_output_is_accepted_by_the_strict_parser()
    {
        var text = BaseDocument
            .Replace("CLIFF 1.1", "cliff 1.1.0")
            .Replace("type: label", "type: \"label\"\nemotion: objective")
            .Replace("<fullscreen>", "<\"full screen\">");

        var document = Cliff.ParseTolerant(text);
        var serialized = Cliff.Serialize(document);
        var reparsed = Cliff.Parse(serialized);

        Assert.DoesNotContain(
            Cliff.Validate(reparsed),
            diagnostic => diagnostic.Severity == CliffSeverity.Error);
    }

    [Fact]
    public void Width_checks_the_longest_plural_branch_not_the_message_syntax()
    {
        var text = BaseDocument
            .Replace("type: label", "type: label\nmax-width: 12")
            .Replace(
                "target: \"全屏\"",
                "target: \"{count, plural, =0 {No messages} one {# message} other {# messages}}\"");

        Assert.DoesNotContain(
            Cliff.Validate(text, new CliffValidateOptions { CheckWidth = true }),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);

        var tooNarrow = text.Replace("max-width: 12", "max-width: 5");
        Assert.Contains(
            Cliff.Validate(tooNarrow, new CliffValidateOptions { CheckWidth = true }),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);
    }

    [Fact]
    public void Width_checks_mf2_match_variants()
    {
        var text = BaseDocument
            .Replace("type: label", "type: label\nmax-width: 14")
            .Replace(
                "target: \"全屏\"",
                "target: \".input {$level :number} .match $level 1 {{1 percent left}} * {{# percent left}}\"");

        Assert.DoesNotContain(
            Cliff.Validate(text, new CliffValidateOptions { CheckWidth = true }),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);

        var tooNarrow = text.Replace("max-width: 14", "max-width: 13");
        Assert.Contains(
            Cliff.Validate(tooNarrow, new CliffValidateOptions { CheckWidth = true }),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);
    }

    [Fact]
    public void Width_treats_a_placeholder_as_one_representative_cell()
    {
        var text = BaseDocument
            .Replace("type: label", "type: label\nmax-width: 5")
            .Replace("target: \"全屏\"", "target: \"Hi {name}!\"");

        Assert.DoesNotContain(
            Cliff.Validate(text, new CliffValidateOptions { CheckWidth = true }),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);
    }

    [Fact]
    public void Width_uses_configured_icu_argument_values()
    {
        var text = BaseDocument
            .Replace("type: label", "type: label\nmax-width: 5")
            .Replace("target: \"全屏\"", "target: \"Hi {name}!\"");

        var arguments = new Dictionary<string, string> { ["name"] = "Alexander" };
        var diagnostics = Cliff.Validate(
            text,
            new CliffValidateOptions { CheckWidth = true, IcuArguments = arguments });

        Assert.Contains(
            diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);
    }

    [Fact]
    public void Width_uses_a_configured_plural_argument_for_the_number_token()
    {
        var text = BaseDocument
            .Replace("type: label", "type: label\nmax-width: 7")
            .Replace(
                "target: \"全屏\"",
                "target: \"{count, plural, other {# items}}\"");

        var arguments = new Dictionary<string, string> { ["count"] = "12345" };
        var diagnostics = Cliff.Validate(
            text,
            new CliffValidateOptions { CheckWidth = true, IcuArguments = arguments });

        Assert.Contains(
            diagnostics,
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{count, plural, one {# item}}")]
    [InlineData("{count, invoice, other {x}}")]
    [InlineData(".match $kind 1 {{one}}")]
    public void Validate_reports_malformed_icu_syntax(string target)
    {
        var text = BaseDocument.Replace("target: \"全屏\"", $"target: \"{target}\"");

        Assert.Contains(
            Cliff.Validate(text),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.IcuMalformed);
    }

    [Fact]
    public void Load_rejects_a_file_over_the_byte_limit_before_reading_it()
    {
        string path = Path.Combine(AppContext.BaseDirectory, $"limit-{Guid.NewGuid():N}.cliff");
        File.WriteAllText(path, new string('x', 1024));

        try
        {
            var exception = Assert.Throws<CliffFormatException>(
                () => Cliff.Load(path, new CliffParseOptions { MaxDocumentBytes = 16 }));
            Assert.Equal(CliffDiagnosticCodes.LimitExceeded, exception.Code);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
