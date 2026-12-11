namespace CliffFormat.Tests;

public sealed class PathResolverTests
{
    [Fact]
    public void Resolve_accepts_a_relative_path_inside_the_root()
    {
        var project = Path.Combine(Path.GetTempPath(), "cliff-project");
        var resolved = CliffPathResolver.Resolve(project, "terms/terms.zh-CN.cliff");

        Assert.StartsWith(Path.GetFullPath(project), resolved, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Resolve_rejects_an_escaping_path()
    {
        var project = Path.Combine(Path.GetTempPath(), "cliff-project");

        Assert.Throws<CliffFormatException>(() =>
            CliffPathResolver.Resolve(project, "../outside.cliff"));
    }

    [Fact]
    public void Resolve_rejects_an_absolute_path()
    {
        var project = Path.Combine(Path.GetTempPath(), "cliff-project");

        Assert.Throws<CliffFormatException>(() =>
            CliffPathResolver.Resolve(project, Path.Combine(project, "terms.cliff")));
    }

    [Fact]
    public void Resolve_wraps_an_invalid_path_in_the_public_exception()
    {
        var project = Path.Combine(Path.GetTempPath(), "cliff-project");

        Assert.Throws<CliffFormatException>(() =>
            CliffPathResolver.Resolve(project, "bad\0path.cliff"));
    }
}
