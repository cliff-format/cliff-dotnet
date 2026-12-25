namespace CliffFormat.Tests;

public sealed class CliffVersionTests
{
    [Theory]
    [InlineData("1.0", 1, 0)]
    [InlineData("1.1", 1, 1)]
    [InlineData("1.2", 1, 2)]
    [InlineData("1.1.0", 1, 1)]
    public void Parse_accepts_supported_versions(string text, int major, int minor)
    {
        var version = CliffVersion.Parse(text);

        Assert.Equal(major, version.Major);
        Assert.Equal(minor, version.Minor);
        Assert.True(version.IsSupported);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("1.3")]
    [InlineData("2.0")]
    [InlineData("1.1.1")]
    [InlineData("CLIFF 1.1")]
    [InlineData("1.x")]
    public void Parse_rejects_invalid_or_unsupported_versions(string text)
    {
        Assert.Throws<FormatException>(() => CliffVersion.Parse(text));
    }

    [Fact]
    public void TryParse_returns_false_without_throwing()
    {
        Assert.False(CliffVersion.TryParse("1.3", out _));
        Assert.False(CliffVersion.TryParse(null, out _));
    }

    [Fact]
    public void ToString_uses_the_canonical_two_part_form()
    {
        Assert.Equal("1.1", CliffVersion.V1_1.ToString());
        Assert.Equal("1.0", CliffVersion.V1_0.ToString());
    }

    [Fact]
    public void Current_is_the_latest_supported_version()
    {
        Assert.Equal(CliffVersion.V1_2, CliffVersion.Current);
        Assert.Equal([CliffVersion.V1_0, CliffVersion.V1_1, CliffVersion.V1_2], CliffVersion.Supported);
    }

    [Fact]
    public void CompareTo_orders_by_major_then_minor()
    {
        Assert.True(CliffVersion.V1_0.CompareTo(CliffVersion.V1_1) < 0);
        Assert.True(CliffVersion.V1_1.CompareTo(CliffVersion.V1_0) > 0);
        Assert.Equal(0, CliffVersion.V1_1.CompareTo(CliffVersion.V1_1));
    }

    [Fact]
    public void Comparison_operators_match_CompareTo()
    {
        Assert.True(CliffVersion.V1_0 < CliffVersion.V1_1);
        Assert.True(CliffVersion.V1_0 <= CliffVersion.V1_0);
        Assert.True(CliffVersion.V1_1 > CliffVersion.V1_0);
        Assert.True(CliffVersion.V1_1 >= CliffVersion.V1_1);
    }
}
