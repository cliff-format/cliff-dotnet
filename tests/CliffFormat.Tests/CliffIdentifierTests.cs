namespace CliffFormat.Tests;

public sealed class CliffIdentifierTests
{
    [Theory]
    [InlineData("Resolution")]
    [InlineData("inv_sword_iron")]
    [InlineData("inv-sword-iron")]
    [InlineData("200")]
    [InlineData("_x")]
    [InlineData("x-")]
    public void IsValidName_accepts_the_specification_character_set(string value)
    {
        Assert.True(CliffIdentifier.IsValidName(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a.b")]
    [InlineData("a b")]
    [InlineData("a/b")]
    [InlineData("分辨率")]
    public void IsValidName_rejects_other_values(string? value)
    {
        Assert.False(CliffIdentifier.IsValidName(value));
    }

    [Theory]
    [InlineData("noun")]
    [InlineData("noun-phrase")]
    [InlineData("a1")]
    [InlineData("x-")]
    public void IsValidTag_accepts_lowercase_kebab_case(string value)
    {
        Assert.True(CliffIdentifier.IsValidTag(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Noun")]
    [InlineData("1a")]
    [InlineData("noun_phrase")]
    [InlineData("noun phrase")]
    public void IsValidTag_rejects_other_values(string? value)
    {
        Assert.False(CliffIdentifier.IsValidTag(value));
    }
}
