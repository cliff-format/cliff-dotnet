using System.Xml.Linq;

namespace CliffFormat.Tests;

public sealed class PublicApiApprovalTests
{
    private static readonly string[] ShippedProjects =
    [
        "CliffFormat",
        "CliffFormat.Converters",
        "CliffFormat.Generators",
        "CliffFormat.MSBuild"
    ];

    [Fact]
    public void Every_shipped_project_has_a_non_empty_public_api_baseline()
    {
        string root = RepositoryRoot();
        foreach (string project in ShippedProjects)
        {
            string path = Path.Combine(root, "src", project, "PublicAPI.Shipped.txt");
            Assert.True(File.Exists(path), $"Missing API baseline: {path}");

            string[] symbols = File.ReadAllLines(path)
                .Where(line => !string.IsNullOrWhiteSpace(line) && !line.StartsWith('#'))
                .ToArray();
            Assert.NotEmpty(symbols);
            Assert.DoesNotContain(symbols, line => line.StartsWith("System.", StringComparison.Ordinal));
            Assert.DoesNotContain(symbols,
                line => line.Contains("System.Collections.Generic.List<", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Package_validation_is_enabled_for_packable_projects()
    {
        string root = RepositoryRoot();
        var props = XDocument.Load(Path.Combine(root, "Directory.Build.props"));

        Assert.Contains(
            props.Descendants("EnablePackageValidation"),
            element => string.Equals(element.Value, "true", StringComparison.OrdinalIgnoreCase));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "cliff-dotnet.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("The repository root was not found.");
    }
}
