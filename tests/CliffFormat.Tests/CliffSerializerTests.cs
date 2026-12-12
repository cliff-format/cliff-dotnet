namespace CliffFormat.Tests;

public sealed class CliffSerializerTests
{
    private const string Source = """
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
    public void Serialize_writes_canonical_cliff()
    {
        CliffDocument document = Cliff.Parse(Source);

        string serialized = Cliff.Serialize(document);

        Assert.Equal(Source + "\n", serialized);
    }

    [Fact]
    public void Serialize_round_trips_through_Parse()
    {
        CliffDocument first = Cliff.Parse(Source);
        CliffDocument second = Cliff.Parse(Cliff.Serialize(first));

        Assert.Equal(first.Header.Namespace, second.Header.Namespace);
        Assert.Equal(first.Header.Clan, second.Header.Clan);
        Assert.Equal(first.Groups[0].Path, second.Groups[0].Path);
        Assert.Equal(first.Groups[0].Entries[0].Id, second.Groups[0].Entries[0].Id);
        Assert.Equal(first.Groups[0].Entries[0].Source, second.Groups[0].Entries[0].Source);
        Assert.Equal(first.Groups[0].Entries[0].Target, second.Groups[0].Entries[0].Target);
        Assert.Equal(first.Groups[0].Entries[0].Status, second.Groups[0].Entries[0].Status);
    }

    [Fact]
    public void Serialize_preserves_the_declared_version()
    {
        CliffDocument document = Cliff.Parse(Source.Replace("CLIFF 1.1", "CLIFF 1.0"));

        Assert.StartsWith("CLIFF 1.0\n", Cliff.Serialize(document), StringComparison.Ordinal);
    }

    [Fact]
    public void Serialize_preserves_extensions_and_quotes_text()
    {
        string text = Source
            .Replace("source: \"Resolution\"", "source: \"A \\\"quote\\\"\"")
            .Replace("status: final", "status: final\nx-note: \"raw\"");
        CliffDocument document = Cliff.Parse(text);

        string serialized = Cliff.Serialize(document);

        Assert.Contains("x-note: \"raw\"", serialized, StringComparison.Ordinal);
        Assert.Contains("source: \"A \\\"quote\\\"\"", serialized, StringComparison.Ordinal);
    }

    [Fact]
    public void Serialize_quotes_an_extension_value_that_is_not_valid_cliff()
    {
        CliffDocument document = Cliff.Parse(Source);
        document.Groups[0].Entries[0].Extensions["x-note"] = "hello: world";

        string serialized = Cliff.Serialize(document);

        Assert.Contains("x-note: \"hello: world\"", serialized, StringComparison.Ordinal);
        CliffDocument reparsed = Cliff.Parse(serialized);
        Assert.Equal("\"hello: world\"", reparsed.Groups[0].Entries[0].Extensions["x-note"]);
    }

    [Fact]
    public void Serialize_rejects_an_extension_key_that_is_not_an_x_name()
    {
        CliffDocument document = Cliff.Parse(Source);
        document.Groups[0].Entries[0].Extensions["note"] = "value";

        Assert.Throws<ArgumentException>(() => Cliff.Serialize(document));
    }
}
