using System.Text;

namespace CliffFormat.Cli.Tests;

public sealed class SyncCommandTests : IDisposable
{
    private readonly TextWriter originalOutput = Console.Out;
    private readonly TextWriter originalError = Console.Error;
    private readonly StringWriter output = new();
    private readonly StringWriter error = new();
    private readonly string directory;

    public SyncCommandTests()
    {
        directory = Path.Combine(AppContext.BaseDirectory, $"sync-{Guid.NewGuid():N}");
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
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public void Sync_writes_source_and_target_documents_and_a_nested_catalog()
    {
        WriteSource(Declaration);

        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));

        string source = ReadCliff("en-US");
        Assert.Contains("namespace: rider-test", source, StringComparison.Ordinal);
        Assert.Contains("[notices]", source, StringComparison.Ordinal);
        Assert.Contains("<missing-dependency>", source, StringComparison.Ordinal);
        Assert.Contains("Shown when a required dependency mod is missing.", source, StringComparison.Ordinal);
        Assert.Contains("max-width: 80", source, StringComparison.Ordinal);
        Assert.Contains("status: initial", source, StringComparison.Ordinal);

        string generated = File.ReadAllText(OutputPath);
        Assert.Contains("public static class Notices", generated, StringComparison.Ordinal);
        Assert.Contains("public const string MissingDependencyKey", generated, StringComparison.Ordinal);
        Assert.Contains("public static string MissingDependency(string culture)", generated, StringComparison.Ordinal);
        Assert.Contains("\"zh-CN\"", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void Sync_preserves_translations_and_is_idempotent()
    {
        WriteSource(Declaration);
        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));

        string path = Path.Combine(directory, "Localization", "zh-CN", "strings.cliff");
        CliffDocument document = Cliff.Load(path);
        document.Groups[0].Entries[0].Target = "缺少必选依赖：{0}";
        document.Groups[0].Entries[0].Status = "translated";
        File.WriteAllText(path, Cliff.Serialize(document));

        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));

        CliffDocument reloaded = Cliff.Load(path);
        Assert.Equal("缺少必选依赖：{0}", reloaded.Groups[0].Entries[0].Target);
        Assert.Equal("translated", reloaded.Groups[0].Entries[0].Status);
        Assert.Contains("缺少必选依赖：{0}", File.ReadAllText(OutputPath), StringComparison.Ordinal);

        output.GetStringBuilder().Clear();
        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));
        Assert.Contains("unchanged", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Sync_updates_a_changed_source_and_resets_the_status()
    {
        WriteSource(Declaration);
        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));

        string path = Path.Combine(directory, "Localization", "zh-CN", "strings.cliff");
        CliffDocument document = Cliff.Load(path);
        document.Groups[0].Entries[0].Target = "旧译文：{0}";
        document.Groups[0].Entries[0].Status = "translated";
        File.WriteAllText(path, Cliff.Serialize(document));

        WriteSource(Declaration.Replace("Restart.", "Restart the game.", StringComparison.Ordinal));
        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));

        CliffDocument reloaded = Cliff.Load(path);
        Assert.Contains("Restart the game.", reloaded.Groups[0].Entries[0].Source, StringComparison.Ordinal);
        Assert.Equal("translated", reloaded.Groups[0].Entries[0].Status);
    }

    [Fact]
    public void Sync_marks_a_target_when_the_status_is_still_initial()
    {
        WriteSource(Declaration);
        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));

        string path = Path.Combine(directory, "Localization", "zh-CN", "strings.cliff");
        CliffDocument document = Cliff.Load(path);
        document.Groups[0].Entries[0].Target = "缺少必选依赖：{0}";
        File.WriteAllText(path, Cliff.Serialize(document));

        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));

        CliffDocument reloaded = Cliff.Load(path);
        Assert.Equal("translated", reloaded.Groups[0].Entries[0].Status);
    }

    [Fact]
    public void Sync_updates_group_metadata_on_existing_documents()
    {
        WriteSource(Declaration);
        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));

        WriteSource(Declaration.Replace(
            "[CliffGroup(Type = \"sentence\")]",
            "[CliffGroup(Type = \"label\")]",
            StringComparison.Ordinal));
        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));

        string zh = ReadCliff("zh-CN");
        Assert.Contains("type: label", zh, StringComparison.Ordinal);
    }

    [Fact]
    public void Sync_keeps_entries_that_are_no_longer_declared_unless_pruned()
    {
        WriteSource(TwoMessages);
        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));

        WriteSource(Declaration);
        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));
        Assert.Contains("<second>", ReadCliff("en-US"), StringComparison.Ordinal);

        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath, "--prune"));
        Assert.DoesNotContain("<second>", ReadCliff("en-US"), StringComparison.Ordinal);
    }

    [Fact]
    public void Sync_builds_nested_group_paths_and_overrides()
    {
        WriteSource(NestedDeclaration);

        Assert.Equal(0, RunSync("--target-language", "zh-CN", "--output", OutputPath));

        string source = ReadCliff("en-US");
        Assert.Contains("[video.advanced]", source, StringComparison.Ordinal);
        Assert.Contains("type: label", source, StringComparison.Ordinal);
        Assert.Contains("<title>", source, StringComparison.Ordinal);

        string generated = File.ReadAllText(OutputPath);
        Assert.Contains("public static class Video", generated, StringComparison.Ordinal);
        Assert.Contains("public static class Advanced", generated, StringComparison.Ordinal);
        Assert.Contains("public static string Title(string culture)", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void Sync_reports_a_message_that_is_not_a_const_string()
    {
        WriteSource(InvalidDeclaration);

        Assert.Equal(1, RunSync("--target-language", "zh-CN", "--output", OutputPath));
        Assert.Contains("const string", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Sync_reports_a_message_declared_on_the_catalog()
    {
        WriteSource(DirectDeclaration);

        Assert.Equal(1, RunSync("--target-language", "zh-CN", "--output", OutputPath));
        Assert.Contains("nested group class", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Sync_reports_a_catalog_without_messages()
    {
        WriteSource("""
            using CliffFormat.Authoring;

            [CliffCatalog("rider-test", "strings")]
            internal static class Strings
            {
                internal static class Empty
                {
                }
            }
            """);

        Assert.Equal(1, RunSync("--target-language", "zh-CN"));
        Assert.Contains("declares no messages", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Sync_dry_run_writes_nothing()
    {
        WriteSource(Declaration);

        Assert.Equal(0, RunSync(
            "--target-language", "zh-CN",
            "--output", OutputPath,
            "--dry-run"));

        Assert.False(File.Exists(Path.Combine(directory, "Localization", "en-US", "strings.cliff")));
        Assert.False(File.Exists(OutputPath));
        Assert.Contains("would write", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("would generate", output.ToString(), StringComparison.Ordinal);
    }

    private int Run(params string[] args)
    {
        output.GetStringBuilder().Clear();
        error.GetStringBuilder().Clear();
        return CliApplication.Run(args);
    }

    private int RunSync(params string[] args)
    {
        var all = new List<string> { "sync", directory, "--root", RootPath };
        all.AddRange(args);
        return Run(all.ToArray());
    }

    private string RootPath => Path.Combine(directory, "Localization");

    private string OutputPath => Path.Combine(directory, "Strings.g.cs");

    private void WriteSource(string text)
    {
        File.WriteAllText(
            Path.Combine(directory, "Strings.cs"),
            text.Replace("\r\n", "\n", StringComparison.Ordinal),
            new UTF8Encoding(false));
    }

    private string ReadCliff(string language)
    {
        return File.ReadAllText(Path.Combine(directory, "Localization", language, "strings.cliff"));
    }

    private const string Declaration = """
        using CliffFormat.Authoring;

        namespace Demo;

        [CliffCatalog("rider-test", "strings")]
        internal static class Strings
        {
            /// <summary>Shown when a required dependency mod is missing.</summary>
            [CliffGroup(Type = "sentence")]
            internal static class Notices
            {
                [CliffMessage(MaxWidth = 80)]
                public const string MissingDependency = "Missing required dependency:\n{0}\nRestart.";
            }
        }
        """;

    private const string TwoMessages = """
        using CliffFormat.Authoring;

        [CliffCatalog("rider-test", "strings")]
        internal static class Strings
        {
            internal static class Notices
            {
                public const string MissingDependency = "Missing required dependency.";

                [CliffMessage]
                public const string Second = "Second.";

                public const string Unrelated = "Not a CLIFF message.";
            }
        }
        """;

    private const string NestedDeclaration = """
        using CliffFormat.Authoring;

        [CliffCatalog("rider-test", "strings")]
        internal static class Strings
        {
            [CliffGroup(Type = "label")]
            internal static class Video
            {
                internal static class Advanced
                {
                    [CliffMessage]
                    public const string Title = "Title";
                }
            }
        }
        """;

    private const string InvalidDeclaration = """
        using CliffFormat.Authoring;

        [CliffCatalog("rider-test", "strings")]
        internal static class Strings
        {
            internal static class Notices
            {
                [CliffMessage]
                public static readonly string MissingDependency = "Missing required dependency.";
            }
        }
        """;

    private const string DirectDeclaration = """
        using CliffFormat.Authoring;

        [CliffCatalog("rider-test", "strings")]
        internal static class Strings
        {
            [CliffMessage]
            public const string MissingDependency = "Missing required dependency.";
        }
        """;
}
