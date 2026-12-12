namespace CliffFormat.Tests;

public sealed class CliffStringTests
{
    [Fact]
    public void Unescape_decodes_double_quoted_escapes()
    {
        Assert.Equal(
            "Anvil says: \"That is a fine blade.\"",
            CliffString.Unescape("Anvil says: \\\"That is a fine blade.\\\"", '"'));
    }

    [Fact]
    public void Unescape_decodes_single_quoted_escapes()
    {
        Assert.Equal("It's fine", CliffString.Unescape("It\\'s fine", '\''));
    }

    [Theory]
    [InlineData("line one\\nline two", "line one\nline two")]
    [InlineData("line one\\rline two", "line one\rline two")]
    [InlineData("a\\tb", "a\tb")]
    [InlineData("a\\\\b", "a\\b")]
    [InlineData("", "")]
    public void Unescape_decodes_shared_escapes(string raw, string expected)
    {
        Assert.Equal(expected, CliffString.Unescape(raw, '"'));
    }

    [Theory]
    [InlineData("bad\\q")]
    [InlineData("trailing\\")]
    [InlineData("unescaped\"quote")]
    [InlineData("wrong\\'quote")]
    public void TryUnescape_rejects_invalid_content(string raw)
    {
        Assert.False(CliffString.TryUnescape(raw, '"', out _, out string? error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void TryUnescape_rejects_a_raw_tab_and_control_characters()
    {
        Assert.False(CliffString.TryUnescape("a\tb", '"', out _, out _));
        Assert.False(CliffString.TryUnescape("a\u0001b", '"', out _, out _));
    }

    [Fact]
    public void Quote_emits_the_minimum_double_quoted_escapes()
    {
        Assert.Equal("\"a\\\"b\"", CliffString.Quote("a\"b"));
        Assert.Equal("\"a\\\\b\"", CliffString.Quote("a\\b"));
        Assert.Equal("\"a\\nb\"", CliffString.Quote("a\nb"));
        Assert.Equal("\"a\\rb\"", CliffString.Quote("a\rb"));
        Assert.Equal("\"a\\tb\"", CliffString.Quote("a\tb"));
        Assert.Equal("\"It's fine\"", CliffString.Quote("It's fine"));
    }

    [Fact]
    public void Quote_round_trips_through_Unescape()
    {
        const string Original = "Anvil says: \"Hi\"\nline\ttab\\slash's";
        string quoted = CliffString.Quote(Original);
        string body = quoted[1..^1];

        Assert.Equal(Original, CliffString.Unescape(body, '"'));
    }

    [Fact]
    public void Quote_rejects_a_control_character_without_an_escape()
    {
        Assert.Throws<ArgumentException>(() => CliffString.Quote("a\u0001b"));
    }
}
