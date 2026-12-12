[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace CliffFormat.Cli.Tests;

public sealed class CliApplicationTests : IDisposable
{
    private const string ValidDocument = """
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

    private const string WidthDocument = """
                                         CLIFF 1.1
                                         namespace: demo
                                         clan: settings
                                         source-language: en-US
                                         target-language: zh-CN

                                         [video]
                                         type: label
                                         max-width: 2

                                         <fullscreen>
                                         source: "Fullscreen"
                                         target: "全屏"
                                         status: final
                                         """;

    private readonly string directory;
    private readonly StringWriter error = new();
    private readonly TextWriter originalError = Console.Error;
    private readonly TextWriter originalOutput = Console.Out;
    private readonly StringWriter output = new();

    public CliApplicationTests()
    {
        directory = Path.Combine(AppContext.BaseDirectory, $"cli-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        Console.SetOut(output);
        Console.SetError(error);
    }

    public void Dispose()
    {
        Console.SetOut(originalOutput);
        Console.SetError(originalError);
        try
        {
            Directory.Delete(directory, true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public void No_arguments_prints_the_usage_and_succeeds()
    {
        Assert.Equal(0, Run());
        Assert.Contains("Usage: cliff-format", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_command_is_a_usage_error()
    {
        Assert.Equal(2, Run("bogus"));
        Assert.Contains("unknown command 'bogus'", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_requires_a_file()
    {
        Assert.Equal(2, Run("validate"));
        Assert.Contains("at least one file", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_accepts_a_conforming_document()
    {
        string path = WriteDocument("good.cliff", ValidDocument);

        Assert.Equal(0, Run("validate", path));
        Assert.Contains("0 error(s), 0 warning(s).", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_rejects_an_invalid_document()
    {
        string path = WriteDocument(
            "invalid.cliff",
            ValidDocument.Replace("source: \"Fullscreen\"", string.Empty));

        Assert.Equal(1, Run("validate", path));
        Assert.Contains("cliff.field.required", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_checks_width_only_when_enabled_and_reports_a_warning()
    {
        string path = WriteDocument("wide.cliff", WidthDocument);

        Assert.Equal(0, Run("validate", path));
        Assert.DoesNotContain("cliff.width", output.ToString(), StringComparison.Ordinal);

        Assert.Equal(0, Run("validate", "--check-width", path));
        Assert.Contains("cliff.width", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_help_succeeds()
    {
        Assert.Equal(0, Run("validate", "--help"));
        Assert.Contains("Usage: cliff-format", output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("generate")]
    [InlineData("export")]
    [InlineData("import")]
    [InlineData("sync")]
    public void Every_command_supports_help(string command)
    {
        Assert.Equal(0, Run(command, "--help"));
        Assert.Contains("Usage: cliff-format", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Tolerant_validation_reports_its_repairs()
    {
        string path = WriteDocument(
            "tolerant.cliff",
            ValidDocument.Replace("status: final", "status: \"final\""));

        Assert.Equal(0, Run("validate", "--tolerant", path));
        Assert.Contains("tag-quote", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("repair(s).", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Import_requires_a_target_language_without_a_target_file()
    {
        string path = WriteResource("neutral.resx");

        Assert.Equal(2, Run("import", path, "--output", Path.Combine(directory, "out.cliff")));
        Assert.Contains("--target-language", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Version_prints_the_package_version()
    {
        Assert.Equal(0, Run("--version"));
        string version = output.ToString().Trim();
        Assert.False(string.IsNullOrEmpty(version));
        Assert.True(char.IsDigit(version[0]), version);
    }

    private int Run(params string[] args)
    {
        output.GetStringBuilder().Clear();
        error.GetStringBuilder().Clear();
        return CliApplication.Run(args);
    }

    private string WriteDocument(string name, string text)
    {
        string path = Path.Combine(directory, name);
        File.WriteAllText(path, text.Replace("\r\n", "\n", StringComparison.Ordinal));
        return path;
    }

    private string WriteResource(string name)
    {
        string path = WriteDocument(
            name,
            "<root><data name=\"hello\"><value>Hello</value></data></root>");
        return path;
    }
}
