namespace CliffFormat.Tests;

public sealed class CliffParserTests
{
    private const string Minimal = """
                                   CLIFF 1.1
                                   namespace: demo
                                   clan: settings
                                   source-language: en-US
                                   target-language: zh-CN

                                   [video]
                                   type: label
                                   max-width: 12

                                   <resolution>
                                   source: "Resolution"
                                   target: "分辨率"
                                   status: final
                                   """;

    [Fact]
    public void Parse_reads_header_groups_and_entries()
    {
        CliffDocument document = Cliff.Parse(Minimal);

        Assert.Equal(CliffVersion.V1_1, document.SpecVersion);
        Assert.Equal("demo", document.Header.Namespace);
        Assert.Equal("settings", document.Header.Clan);
        Assert.Equal("en-US", document.Header.SourceLanguage);
        Assert.Equal("zh-CN", document.Header.TargetLanguage);
        Assert.Single(document.Groups);

        CliffGroup group = document.Groups[0];
        Assert.Equal("video", group.Path);
        Assert.Equal("label", group.Type);
        Assert.Equal(12, group.MaxWidth);
        Assert.Single(group.Entries);

        CliffEntry entry = group.Entries[0];
        Assert.Equal("resolution", entry.Id);
        Assert.Equal("Resolution", entry.Source);
        Assert.Equal("分辨率", entry.Target);
        Assert.Equal("final", entry.Status);
    }

    [Fact]
    public void Parse_reads_adjacent_strings_and_continuations()
    {
        string text = string.Join('\n', "CLIFF 1.1", "namespace: demo", "clan: strings", "source-language: en-US",
            "target-language: zh-CN", "info: \"first \" \"second\"", "      \" third\"", "dependency: [\"a.cliff\"]",
            "            [\"b.cliff\"]", "", "[main]", "type: sentence", "", "<save>", "source: \"Save\"",
            "target: \"保存\"", "status: final");

        CliffDocument document = Cliff.Parse(text);

        Assert.Equal("first second third", document.Header.Info);
        Assert.Equal(["a.cliff", "b.cliff"], document.Header.Dependencies);
    }

    [Fact]
    public void Parse_preserves_identifiers_and_reads_terminators()
    {
        string text = string.Join('\n', "CLIFF 1.1", "namespace: Demo_1", "clan: Settings-2", "source-language: en-US",
            "target-language: zh-CN", "", "[Video.Advanced];", "type: label,", "", "<Bad_ID>", "source: \"Save\",",
            "target: \"保存\"", "status: final;");

        CliffDocument document = Cliff.Parse(text);

        Assert.Equal("Demo_1", document.Header.Namespace);
        Assert.Equal("Settings-2", document.Header.Clan);
        Assert.Equal("Video.Advanced", document.Groups[0].Path);
        Assert.Equal("Bad_ID", document.Groups[0].Entries[0].Id);
    }

    [Fact]
    public void Parse_ignores_comments_and_blank_lines()
    {
        string text = "# note\n\n" + Minimal;
        CliffDocument document = Cliff.Parse(text);

        Assert.Single(document.Groups);
    }

    [Fact]
    public void Parse_rejects_an_unsupported_version()
    {
        CliffFormatException exception = Assert.Throws<CliffFormatException>(() => Cliff.Parse("CLIFF 3.0\n"));

        Assert.Equal(1, exception.Line);
        Assert.Equal(CliffDiagnosticCodes.UnsupportedVersion, exception.Code);
    }

    [Fact]
    public void Parse_rejects_a_duplicate_field()
    {
        string text = Minimal.Replace("source: \"Resolution\"", "source: \"Resolution\"\nsource: \"Again\"");

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
    }

    [Fact]
    public void Parse_rejects_an_unknown_key()
    {
        string text = Minimal.Replace("status: final", "status: final\nformat: mf1");

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
    }

    [Fact]
    public void Parse_rejects_an_entry_before_a_section()
    {
        string text = "CLIFF 1.1\nnamespace: demo\nclan: x\nsource-language: en\ntarget-language: fr\n\n<save>\n";

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
    }

    [Fact]
    public void Parse_rejects_a_quoted_tag()
    {
        string text = Minimal.Replace("type: label", "type: \"label\"");

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
    }

    [Fact]
    public void Parse_rejects_a_single_line_list_that_spans_lines()
    {
        string text = Minimal.Replace("max-width: 12", "max-width: 12\nemotion: [calm,\n  objective]");

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
    }

    [Fact]
    public void Parse_rejects_a_bare_cr()
    {
        string text = Minimal.Replace("\n", "\r");

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text));
    }

    [Fact]
    public void Parse_enforces_the_entry_limit()
    {
        string text = Minimal.Replace("<resolution>",
            "<resolution>\n<other>\nsource: \"Other\"\ntarget: \"其他\"\nstatus: final\n");
        var options = new CliffParseOptions { MaxEntries = 1 };

        Assert.Throws<CliffFormatException>(() => Cliff.Parse(text, options));
    }

    [Fact]
    public void Parse_accepts_tolerant_mode_for_strict_input()
    {
        CliffDocument document = Cliff.Parse(Minimal, new CliffParseOptions { Tolerant = true });

        Assert.Empty(document.Repairs);
        Assert.Single(document.Groups);
    }

    [Fact]
    public void Load_sets_the_source_path()
    {
        string path = Path.Combine(AppContext.BaseDirectory, $"cliff-{Guid.NewGuid():N}.cliff");
        File.WriteAllText(path, Minimal);

        CliffDocument document = Cliff.Load(path);

        Assert.Equal(path, document.Path);
        Assert.Single(document.Groups);
    }
}
