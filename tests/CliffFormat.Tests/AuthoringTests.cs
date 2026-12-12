using CliffFormat.Authoring;

namespace CliffFormat.Tests;

public sealed class AuthoringTests
{
    [Theory]
    [InlineData("MissingDependency", "missing-dependency")]
    [InlineData("HTTPError", "http-error")]
    [InlineData("Error404Code", "error404-code")]
    [InlineData("_value", "value")]
    [InlineData("value_2", "value-2")]
    [InlineData("already-kebab", "already-kebab")]
    public void ToKebabCase_splits_words_and_separators(string member, string expected)
    {
        Assert.Equal(expected, CliffNaming.ToKebabCase(member));
    }

    [Theory]
    [InlineData("missing-dependency", "MissingDependency")]
    [InlineData("http-error", "HttpError")]
    [InlineData("value_2", "Value2")]
    [InlineData("video.advanced", "VideoAdvanced")]
    public void ToPascalCase_joins_separated_words(string name, string expected)
    {
        Assert.Equal(expected, CliffNaming.ToPascalCase(name));
    }

    [Fact]
    public void Naming_rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => CliffNaming.ToKebabCase(null!));
        Assert.Throws<ArgumentNullException>(() => CliffNaming.ToPascalCase(null!));
    }

    [Fact]
    public void Catalog_attribute_validates_its_constructor_and_has_defaults()
    {
        Assert.Throws<ArgumentNullException>(() => new CliffCatalogAttribute(null!, "settings"));
        Assert.Throws<ArgumentNullException>(() => new CliffCatalogAttribute("demo", null!));
        Assert.Throws<ArgumentException>(() => new CliffCatalogAttribute(string.Empty, "settings"));
        Assert.Throws<ArgumentException>(() => new CliffCatalogAttribute("demo", string.Empty));

        var attribute = new CliffCatalogAttribute("demo", "settings");
        Assert.Equal("demo", attribute.Namespace);
        Assert.Equal("settings", attribute.Clan);
        Assert.Equal("en-US", attribute.SourceLanguage);
        Assert.Equal("sentence", attribute.DefaultType);
    }
}
