namespace CliffFormat.Conformance.Tests;

public sealed class CliffTolerantConformanceTests
{
    private static readonly string[] Unrepairable =
    [
        "unrepairable.zh-CN.cliff",
        "quoted-unknown-key.zh-CN.cliff",
        "closing-tag.zh-CN.cliff"
    ];

    [Fact]
    public void Tolerant_fixtures_are_repaired_and_validate()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(Path.Combine(root, "tolerant"), "*.cliff"))
        {
            if (Unrepairable.Contains(Path.GetFileName(path), StringComparer.Ordinal))
            {
                continue;
            }

            CliffDocument document = Cliff.ParseTolerant(File.ReadAllText(path));
            CliffDiagnostic[] errors = Cliff.Validate(document)
                .Where(diagnostic => diagnostic.Severity == CliffSeverity.Error)
                .ToArray();

            Assert.True(
                errors.Length == 0,
                $"{Path.GetFileName(path)}: {string.Join("; ", errors.Select(error => error.Message))}");
            Assert.NotEmpty(document.Repairs);
        }
    }

    [Fact]
    public void Tolerant_unrepairable_fixtures_are_refused()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        foreach (string name in Unrepairable)
        {
            string path = Path.Combine(root, "tolerant", name);
            bool rejected = false;
            try
            {
                CliffDocument document = Cliff.ParseTolerant(File.ReadAllText(path));
                rejected = Cliff.Validate(document)
                    .Any(diagnostic => diagnostic.Severity == CliffSeverity.Error);
            }
            catch (CliffFormatException)
            {
                rejected = true;
            }

            Assert.True(rejected, $"{name} was accepted.");
        }
    }

    [Theory]
    [InlineData("quoted-key.zh-CN.cliff", 3, "name-quote")]
    [InlineData("quoted-id-and-bare-list.zh-CN.cliff", 4, null)]
    [InlineData("terminators-and-quoted-tags.zh-CN.cliff", 4, null)]
    [InlineData("version-line.zh-CN.cliff", 1, "version")]
    [InlineData("bare-list.zh-CN.cliff", 3, "list-shape")]
    [InlineData("repeated-field.zh-CN.cliff", 3, "field-repeat")]
    [InlineData("quoted-tags.zh-CN.cliff", 5, "tag-quote")]
    public void Tolerant_fixtures_report_the_expected_repairs(
        string name,
        int count,
        string? category)
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        CliffDocument document = Cliff.ParseTolerant(File.ReadAllText(Path.Combine(root, "tolerant", name)));

        Assert.Equal(count, document.Repairs.Count);
        if (category is not null)
        {
            Assert.All(document.Repairs, repair => Assert.Equal(category, repair.Category));
        }
    }

    [Fact]
    public void Tolerant_fixtures_serialize_into_strict_documents()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(Path.Combine(root, "tolerant"), "*.cliff"))
        {
            if (Unrepairable.Contains(Path.GetFileName(path), StringComparer.Ordinal))
            {
                continue;
            }

            CliffDocument document = Cliff.ParseTolerant(File.ReadAllText(path));
            CliffDocument reparsed = Cliff.Parse(Cliff.Serialize(document));

            Assert.DoesNotContain(
                Cliff.Validate(reparsed),
                diagnostic => diagnostic.Severity == CliffSeverity.Error);
        }
    }
}
