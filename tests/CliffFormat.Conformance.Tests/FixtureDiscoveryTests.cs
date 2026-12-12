namespace CliffFormat.Conformance.Tests;

public sealed class FixtureDiscoveryTests
{
    [Fact]
    public void Fixtures_are_discoverable_when_the_sibling_checkout_exists()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        Assert.True(Directory.Exists(Path.Combine(root, "valid")));
        Assert.True(Directory.Exists(Path.Combine(root, "invalid")));
        Assert.NotEmpty(Directory.EnumerateFiles(root, "*.cliff", SearchOption.AllDirectories));
    }

    [Fact]
    public void Fixture_suites_contain_every_documented_file()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        foreach (string name in new[]
                 {
                     "valid/settings.zh-CN.cliff",
                     "valid/glossary.en-US.cliff",
                     "invalid/missing-source.zh-CN.cliff",
                     "invalid/duplicate-source.zh-CN.cliff",
                     "tolerant/quoted-key.zh-CN.cliff",
                     "style/identifier-shapes.zh-CN.cliff",
                     "layout/filename-mismatch.zh-CN.cliff",
                     "layout/ja-JP/settings.cliff",
                     "layout/ja-JP/settings.zh-CN.cliff",
                     "layout/ja-JP/settings_bad.cliff"
                 })
        {
            Assert.True(
                File.Exists(Path.Combine(root, name)),
                $"Missing fixture '{name}'.");
        }
    }

    [Fact]
    public void Fixture_suites_have_the_expected_size()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        static int Count(string directory, string pattern)
        {
            return Directory.Exists(directory)
                ? Directory.EnumerateFiles(directory, pattern, SearchOption.AllDirectories).Count()
                : 0;
        }

        Assert.True(Count(Path.Combine(root, "valid"), "*.cliff") >= 13);
        Assert.True(Count(Path.Combine(root, "invalid"), "*.cliff") >= 27);
        Assert.True(Count(Path.Combine(root, "tolerant"), "*.cliff") >= 12);
        Assert.True(Count(Path.Combine(root, "style"), "*.cliff") >= 2);
        Assert.True(Count(Path.Combine(root, "layout"), "*.cliff") >= 4);
    }

    [Fact]
    public void A_configured_fixture_root_must_exist()
    {
        string? configured = Environment.GetEnvironmentVariable("CLIFF_TEST_ROOT");
        if (string.IsNullOrWhiteSpace(configured))
        {
            return;
        }

        Assert.True(Directory.Exists(configured));
    }
}
