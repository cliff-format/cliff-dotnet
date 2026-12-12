namespace CliffFormat.Tests;

public sealed class CliffTolerantSpecTests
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
    public void Tolerant_rejects_a_missing_version_line()
    {
        string text = BaseDocument.Replace("CLIFF 1.1\n", string.Empty);

        Assert.Throws<CliffFormatException>(() => Cliff.ParseTolerant(text));
    }

    [Fact]
    public void Tolerant_rejects_tag_case_folding()
    {
        string text = BaseDocument.Replace("status: final", "status: Final");

        Assert.Throws<CliffFormatException>(() => Cliff.ParseTolerant(text));
    }

    [Fact]
    public void Tolerant_rejects_a_nested_list()
    {
        string text = BaseDocument.Replace("type: label", "type: label\nemotion: [[calm]]");

        Assert.Throws<CliffFormatException>(() => Cliff.ParseTolerant(text));
    }

    [Fact]
    public void Tolerant_rejects_a_missing_source()
    {
        string text = BaseDocument.Replace("source: \"Fullscreen\"\n", string.Empty);

        Assert.Throws<CliffFormatException>(() => Cliff.ParseTolerant(text));
    }

    [Fact]
    public void Tolerant_normalizes_a_header_name()
    {
        string text = BaseDocument.Replace("namespace: demo", "namespace: My Namespace");
        CliffDocument document = Cliff.ParseTolerant(text);

        Assert.Equal("My-Namespace", document.Header.Namespace);
        Assert.Contains(document.Repairs, repair => repair.Category == "name-normalized");
    }

    [Fact]
    public void Tolerant_rejects_a_repeated_extension_field()
    {
        string text = BaseDocument.Replace("type: label", "type: label\nx-note: \"one\"\nx-note: \"two\"");

        CliffFormatException exception = Assert.Throws<CliffFormatException>(() => Cliff.ParseTolerant(text));
        Assert.Equal(CliffDiagnosticCodes.DuplicateField, exception.Code);
    }

    [Fact]
    public void Tolerant_can_reject_instead_of_disambiguating_collisions()
    {
        string text = BaseDocument.Replace("<fullscreen>", "<fullscreen>\n\n<fullscreen>");

        CliffFormatException exception = Assert.Throws<CliffFormatException>(() =>
            Cliff.ParseTolerant(text, new CliffParseOptions
            {
                CollisionBehavior = CliffCollisionBehavior.Reject
            }));
        Assert.Contains("Duplicate identifier", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Tolerant_validation_error_carries_the_repairs_already_applied()
    {
        string text = BaseDocument
            .Replace("CLIFF 1.1", "cliff 1.1.0")
            .Replace("source: \"Fullscreen\"\n", string.Empty);

        CliffFormatException exception = Assert.Throws<CliffFormatException>(() => Cliff.ParseTolerant(text));

        Assert.Contains(exception.Repairs, repair => repair.Category == "version");
    }

    [Fact]
    public void Tolerant_parser_error_carries_the_repairs_already_applied()
    {
        string text = BaseDocument
            .Replace("CLIFF 1.1", "cliff 1.1.0")
            .Replace("clan: settings", "clan: settings\nunknown: value");

        CliffFormatException exception = Assert.Throws<CliffFormatException>(() => Cliff.ParseTolerant(text));

        Assert.Contains(exception.Repairs, repair => repair.Category == "version");
    }
}
