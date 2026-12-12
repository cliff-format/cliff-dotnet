namespace CliffFormat.Conformance.Tests;

internal static class FixtureLocator
{
    private const string RequireVariable = "CLIFF_REQUIRE_FIXTURES";

    public static bool TryGetRoot(out string root)
    {
        root = string.Empty;

        string? configured = Environment.GetEnvironmentVariable("CLIFF_TEST_ROOT");
        if (!string.IsNullOrWhiteSpace(configured) && Directory.Exists(configured))
        {
            root = Path.GetFullPath(configured);
            return true;
        }

        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.GetFullPath(
                Path.Combine(directory.FullName, "..", "cliff-test", "tests", "fixtures"));

            if (Directory.Exists(candidate))
            {
                root = candidate;
                return true;
            }

            directory = directory.Parent;
        }

        return false;
    }

    /// <summary>
    ///     Finds the fixture root, or fails when <c>CLIFF_REQUIRE_FIXTURES=1</c> says
    ///     that a run without fixtures is a configuration error rather than a skip.
    /// </summary>
    public static bool RequireOrSkip(out string root)
    {
        if (TryGetRoot(out root))
        {
            return true;
        }

        ThrowIfRequired("conformance fixtures");
        return false;
    }

    public static bool RequireOrSkipExamples(out string root)
    {
        if (TryGetSpecExamples(out root))
        {
            return true;
        }

        ThrowIfRequired("specification examples");
        return false;
    }

    private static void ThrowIfRequired(string input)
    {
        if (string.Equals(
                Environment.GetEnvironmentVariable(RequireVariable),
                "1",
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"The {input} are required by {RequireVariable}=1 but were not found. " +
                "Set CLIFF_TEST_ROOT and CLIFF_SPEC_ROOT to the pinned checkouts.");
        }
    }

    public static bool TryGetSpecExamples(out string root)
    {
        root = string.Empty;

        string? configured = Environment.GetEnvironmentVariable("CLIFF_SPEC_ROOT");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            string candidate = Path.Combine(configured, "spec", "examples");
            if (Directory.Exists(candidate))
            {
                root = Path.GetFullPath(candidate);
                return true;
            }
        }

        if (TryGetRoot(out string fixtures))
        {
            string candidate = Path.GetFullPath(
                Path.Combine(fixtures, "..", "..", "..", "cliff", "spec", "examples"));
            if (Directory.Exists(candidate))
            {
                root = candidate;
                return true;
            }
        }

        return false;
    }
}
