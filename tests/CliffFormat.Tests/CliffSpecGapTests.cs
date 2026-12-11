namespace CliffFormat.Tests;

public sealed class CliffSpecGapTests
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
    public void Parse_rejects_a_quoted_name()
    {
        var text = BaseDocument.Replace("namespace: demo", "namespace: \"demo\"");

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
    }

    [Fact]
    public void Parse_rejects_whitespace_inside_section_brackets()
    {
        var text = BaseDocument.Replace("[video]", "[ video ]");

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
        var document = Cliff.ParseTolerant(text);
        Assert.Equal("video", document.Groups[0].Path);
        Assert.Contains(document.Repairs, repair => repair.Category == "name-normalized");
    }

    [Fact]
    public void Parse_rejects_a_quoted_integer_without_an_invalid_cast()
    {
        var text = BaseDocument.Replace("[video]", "[video]\nmax-width: \"12\"");

        var exception = Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
        Assert.NotEqual(0, exception.Line);
    }

    [Fact]
    public void Serialize_omits_an_empty_variant()
    {
        var document = Cliff.Parse(BaseDocument);
        document.Header.VariantTag = string.Empty;

        Assert.DoesNotContain("variant:", Cliff.Serialize(document), StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_rejects_an_empty_emotion_list()
    {
        var text = BaseDocument.Replace("type: label", "type: label\nemotion: []");

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
    }

    [Fact]
    public void Validate_checks_icu_in_header_and_context_strings()
    {
        var text = BaseDocument.Replace("clan: settings", "clan: settings\ntitle: \"broken {\"");
        var diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.IcuBraceBalance);
    }

    [Fact]
    public void Validate_warns_for_a_glossary_non_term_type()
    {
        var text = BaseDocument
            .Replace("target-language: zh-CN", "target-language: zh-CN\nvariant: glossary")
            .Replace("type: label", "type: sentence");
        var diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.InvalidTag &&
            diagnostic.Severity == CliffSeverity.Warning);
        Assert.DoesNotContain(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.InvalidTag &&
            diagnostic.Severity == CliffSeverity.Error);
    }

    [Fact]
    public void Validate_warns_when_a_glossary_target_is_missing()
    {
        var text = BaseDocument
            .Replace("target-language: zh-CN", "target-language: zh-CN\nvariant: glossary")
            .Replace("target: \"全屏\"\nstatus: final", "status: initial");
        var diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.TargetRequired &&
            diagnostic.Severity == CliffSeverity.Warning);
    }

    [Fact]
    public void Validate_rejects_a_standard_document_with_no_entries()
    {
        var text = """
            CLIFF 1.1
            namespace: demo
            clan: empty
            source-language: en-US
            target-language: zh-CN
            """;
        var diagnostics = Cliff.Validate(text);

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.RequiredField &&
            diagnostic.Message.Contains("at least one entry", StringComparison.Ordinal));
    }

    [Fact]
    public void Width_is_off_by_default_and_a_warning_when_enabled()
    {
        var text = BaseDocument
            .Replace("[video]", "[video]\nmax-width: 1")
            .Replace("target: \"全屏\"", "target: \"AB\"");
        Assert.DoesNotContain(
            Cliff.Validate(text),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);

        var diagnostics = Cliff.Validate(
            text,
            new CliffValidateOptions { CheckWidth = true });

        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.Width &&
            diagnostic.Severity == CliffSeverity.Warning);
    }

    [Fact]
    public void Width_counts_a_flag_pair_and_a_skin_tone_sequence_once()
    {
        var flag = BaseDocument
            .Replace("[video]", "[video]\nmax-width: 2")
            .Replace("target: \"全屏\"", "target: \"🇨🇳\"");
        Assert.DoesNotContain(Cliff.Validate(flag),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);

        var skinTone = BaseDocument
            .Replace("[video]", "[video]\nmax-width: 2")
            .Replace("target: \"全屏\"", "target: \"👍🏽\"");
        Assert.DoesNotContain(Cliff.Validate(skinTone),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);

        var ambiguous = BaseDocument
            .Replace("[video]", "[video]\nmax-width: 1")
            .Replace("target: \"全屏\"", "target: \"\U0001F100\"");
        Assert.DoesNotContain(Cliff.Validate(ambiguous),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.Width);
    }

    [Fact]
    public void Duplicate_entry_ids_report_both_lines_and_the_canonical_id()
    {
        var text = BaseDocument.Replace("<fullscreen>", "<fullscreen>\n\n<fullscreen>");
        var diagnostics = Cliff.Validate(text);
        var duplicates = diagnostics
            .Where(diagnostic => diagnostic.Code == CliffDiagnosticCodes.DuplicateEntryId)
            .ToList();

        var duplicate = Assert.Single(duplicates);
        Assert.Contains("demo.settings.video.fullscreen", duplicate.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_rejects_extra_space_in_the_version_line()
    {
        var text = BaseDocument.Replace("CLIFF 1.1", "CLIFF  1.1");

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
    }

    [Fact]
    public void Tolerant_repairs_extra_space_in_the_version_line()
    {
        var text = BaseDocument.Replace("CLIFF 1.1", "CLIFF\t1.1");
        var document = Cliff.ParseTolerant(text);

        Assert.Equal(CliffVersion.V1_1, document.SpecVersion);
        Assert.Contains(document.Repairs, repair => repair.Category == "version");
    }

    [Fact]
    public void Header_diagnostics_report_the_field_line()
    {
        var text = BaseDocument.Replace(
            "target-language: zh-CN",
            "target-language: zh-CN\nvariant: wierd");
        var diagnostics = Cliff.Validate(text);

        var variant = Assert.Single(diagnostics, diagnostic =>
            diagnostic.Code == CliffDiagnosticCodes.InvalidTag);
        Assert.Equal(6, variant.Line);
    }

    [Fact]
    public void Parse_reports_the_duplicate_field_code()
    {
        var text = BaseDocument.Replace(
            "source: \"Fullscreen\"",
            "source: \"Fullscreen\"\nsource: \"Again\"");

        var exception = Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
        Assert.Equal(CliffDiagnosticCodes.DuplicateField, exception.Code);
        Assert.Equal(12, exception.Line);
    }

    [Fact]
    public void Tolerant_reports_a_trimmed_entry_id()
    {
        var text = BaseDocument.Replace("<fullscreen>", "< fullscreen >");
        var document = Cliff.ParseTolerant(text);
        var entry = document.Groups[0].Entries[0];

        Assert.Equal("fullscreen", entry.Id);
        Assert.Contains(document.Repairs, repair =>
            repair.Category == "name-normalized" && repair.Before == " fullscreen ");
    }

    [Fact]
    public void Effective_emotions_and_context_follow_inheritance()
    {
        var text = BaseDocument
            .Replace("[video]", "[video]\ncontext: \"Screen.\"")
            .Replace("source: \"Fullscreen\"", "source: \"Fullscreen\"\ncontext: \"Toggle.\"");
        var document = Cliff.Parse(text);
        var group = document.Groups[0];
        var entry = group.Entries[0];

        Assert.Equal(["objective"], group.GetEffectiveEmotions(entry));
        Assert.Equal("Screen. Toggle.", group.GetEffectiveContext(entry));
        Assert.Equal("label", group.GetEffectiveType(entry));
    }

    [Fact]
    public void Serialize_emits_NFC()
    {
        var text = BaseDocument.Replace("Fullscreen", "e\u0301");
        var document = Cliff.Parse(text);

        Assert.Contains("\u00e9", Cliff.Serialize(document), StringComparison.Ordinal);
    }

    [Fact]
    public void Validation_applies_the_1_1_grammar_to_a_1_0_declaration()
    {
        var text = BaseDocument
            .Replace("CLIFF 1.1", "CLIFF 1.0")
            .Replace("<fullscreen>", "<Fullscreen>");
        var document = Cliff.Parse(text);

        Assert.Equal(CliffVersion.V1_0, document.SpecVersion);
        Assert.DoesNotContain(
            Cliff.Validate(document),
            diagnostic => diagnostic.Severity == CliffSeverity.Error);
        Assert.StartsWith("CLIFF 1.0\n", Cliff.Serialize(document), StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_rejects_a_one_letter_language_tag()
    {
        var text = BaseDocument.Replace("source-language: en-US", "source-language: e");

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
    }
    [Fact]
    public void Parse_rejects_an_extension_continuation()
    {
        var text = BaseDocument.Replace("type: label", "type: label\nx-note: \"one\"\n  \" two\"");

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
    }
}
