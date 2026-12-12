namespace CliffFormat.Tests;

public sealed class LoadTests : IDisposable
{
    private readonly string directory = Path.Combine(
        AppContext.BaseDirectory,
        "load-" + Guid.NewGuid().ToString("N"));

    public LoadTests()
    {
        Directory.CreateDirectory(directory);
    }

    public void Dispose()
    {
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
    public void LoadAll_reads_files_in_path_order()
    {
        string first = Write("en-US/settings.cliff", Document("en-US", string.Empty));
        string second = Write("zh-CN/settings.cliff", Document("zh-CN", "target: \"\u5206\u8fa8\u7387\"\n"));

        IReadOnlyList<CliffDocument> documents = Cliff.LoadAll(new[] { first, second });

        Assert.Equal(2, documents.Count);
        Assert.Equal("en-US", documents[0].Header.TargetLanguage);
        Assert.Equal("zh-CN", documents[1].Header.TargetLanguage);
    }

    [Fact]
    public void LoadDirectory_orders_files_and_builds_a_translation_set()
    {
        Write("zh-CN/settings.cliff", Document("zh-CN", "target: \"\u5206\u8fa8\u7387\"\n"));
        Write("en-US/settings.cliff", Document("en-US", string.Empty));

        IReadOnlyList<CliffDocument> documents = Cliff.LoadDirectory(directory);
        Assert.Equal(2, documents.Count);
        Assert.Equal("en-US", documents[0].Header.TargetLanguage);

        var set = CliffTranslationSet.LoadDirectory(directory);
        Assert.Empty(set.Diagnostics);
        Assert.Equal("demo.settings.video.resolution", Assert.Single(set.Units).CanonicalId);
    }

    private string Write(string relativePath, string text)
    {
        string path = Path.Combine(directory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text.Replace("\r\n", "\n", StringComparison.Ordinal));
        return path;
    }

    private static string Document(string language, string extra)
    {
        return "CLIFF 1.1\n" +
               "namespace: demo\n" +
               "clan: settings\n" +
               "source-language: en-US\n" +
               "target-language: " + language + "\n\n" +
               "[video]\n" +
               "type: noun\n\n" +
               "<resolution>\n" +
               "source: \"Resolution\"\n" +
               extra +
               "status: " + (extra.Length == 0 ? "initial" : "translated") + "\n";
    }
}
