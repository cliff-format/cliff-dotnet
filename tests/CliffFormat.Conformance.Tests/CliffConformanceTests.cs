namespace CliffFormat.Conformance.Tests;

public sealed class CliffConformanceTests
{
    [Fact]
    public void Valid_fixtures_parse_and_validate_without_errors()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(Path.Combine(root, "valid"), "*.cliff"))
        {
            CliffDocument document = Cliff.Load(path);
            CliffDiagnostic[] errors = Cliff.Validate(document)
                .Where(diagnostic => diagnostic.Severity == CliffSeverity.Error)
                .ToArray();

            Assert.True(
                errors.Length == 0,
                $"{Path.GetFileName(path)}: {string.Join("; ", errors.Select(error => error.Message))}");
        }
    }

    [Fact]
    public void Valid_fixtures_round_trip_through_serialization()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(Path.Combine(root, "valid"), "*.cliff"))
        {
            CliffDocument document = Cliff.Load(path);
            string serialized = Cliff.Serialize(document);
            CliffDocument reparsed = Cliff.Parse(serialized);
            CliffDiagnostic[] errors = Cliff.Validate(reparsed)
                .Where(diagnostic => diagnostic.Severity == CliffSeverity.Error)
                .ToArray();

            Assert.True(
                errors.Length == 0,
                $"{Path.GetFileName(path)} did not round-trip: {string.Join("; ", errors.Select(error => error.Message))}");
        }
    }

    [Fact]
    public void Layout_fixture_reports_a_warning_by_default_and_an_error_when_enabled()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        CliffDocument document = Cliff.Load(Path.Combine(root, "layout", "filename-mismatch.zh-CN.cliff"));
        CliffDiagnostic warning = Assert.Single(
            Cliff.Validate(document),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.LayoutMismatch);
        Assert.Equal(CliffSeverity.Warning, warning.Severity);

        CliffDiagnostic error = Assert.Single(
            Cliff.Validate(document, new CliffValidateOptions { CheckLayout = true }),
            diagnostic => diagnostic.Code == CliffDiagnosticCodes.LayoutMismatch);
        Assert.Equal(CliffSeverity.Error, error.Severity);
    }

    [Theory]
    [InlineData("filename-mismatch.zh-CN.cliff", "Flat layout mismatch", 1)]
    [InlineData("ja-JP/settings.cliff", "directory 'ja-JP' does not match target-language", 1)]
    [InlineData("ja-JP/settings.zh-CN.cliff", "file name 'settings.zh-CN' does not match clan", 2)]
    [InlineData("ja-JP/settings_bad.cliff", "file name 'settings_bad' does not match clan", 1)]
    public void Every_layout_fixture_reports_its_mismatch(string name, string message, int count)
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        CliffDocument document = Cliff.Load(Path.Combine(root, "layout", name));
        var warnings = Cliff.Validate(document)
            .Where(diagnostic => diagnostic.Code == CliffDiagnosticCodes.LayoutMismatch)
            .ToList();
        Assert.Equal(count, warnings.Count);
        Assert.All(warnings, warning => Assert.Equal(CliffSeverity.Warning, warning.Severity));
        Assert.Contains(warnings, warning =>
            warning.Message.Contains(message, StringComparison.Ordinal));

        var errors = Cliff.Validate(document, new CliffValidateOptions { CheckLayout = true })
            .Where(diagnostic => diagnostic.Code == CliffDiagnosticCodes.LayoutMismatch)
            .ToList();
        Assert.Equal(count, errors.Count);
        Assert.All(errors, error => Assert.Equal(CliffSeverity.Error, error.Severity));
    }

    [Fact]
    public void Style_fixtures_report_style_warnings_without_errors()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        foreach (string name in new[] { "identifier-shapes.zh-CN.cliff", "terminators.zh-CN.cliff" })
        {
            CliffDocument document = Cliff.Load(Path.Combine(root, "style", name));
            IReadOnlyList<CliffDiagnostic> diagnostics = Cliff.Validate(
                document,
                new CliffValidateOptions { CheckStyle = true });

            Assert.False(diagnostics.HasErrors());
            Assert.Contains(diagnostics, diagnostic =>
                diagnostic.Code == CliffDiagnosticCodes.Style);
        }
    }

    [Fact]
    public void Invalid_fixtures_are_rejected()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(Path.Combine(root, "invalid"), "*.cliff"))
        {
            bool rejected = false;
            try
            {
                CliffDocument document = Cliff.Load(path);
                rejected = Cliff.Validate(document)
                    .Any(diagnostic => diagnostic.Severity == CliffSeverity.Error);
            }
            catch (CliffFormatException)
            {
                rejected = true;
            }

            Assert.True(rejected, $"{Path.GetFileName(path)} was accepted.");
        }
    }

    [Fact]
    public void Invalid_fixtures_report_the_intended_error_class()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        var expected = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["bad-version.zh-CN.cliff"] = CliffDiagnosticCodes.UnsupportedVersion,
            ["bare-cr.zh-CN.cliff"] = null,
            ["bare-entry-id.zh-CN.cliff"] = CliffDiagnosticCodes.Syntax,
            ["double-terminator.zh-CN.cliff"] = CliffDiagnosticCodes.Syntax,
            ["duplicate-entry-id.zh-CN.cliff"] = CliffDiagnosticCodes.DuplicateEntryId,
            ["duplicate-section.zh-CN.cliff"] = CliffDiagnosticCodes.DuplicateGroup,
            ["duplicate-source.zh-CN.cliff"] = CliffDiagnosticCodes.DuplicateField,
            ["entry-before-section.zh-CN.cliff"] = CliffDiagnosticCodes.Syntax,
            ["invalid-emotion.zh-CN.cliff"] = CliffDiagnosticCodes.InvalidTag,
            ["invalid-status.zh-CN.cliff"] = CliffDiagnosticCodes.InvalidTag,
            ["invalid-type.zh-CN.cliff"] = CliffDiagnosticCodes.InvalidTag,
            ["list-cross-line.zh-CN.cliff"] = CliffDiagnosticCodes.Syntax,
            ["max-width-zero.zh-CN.cliff"] = CliffDiagnosticCodes.Syntax,
            ["missing-clan.zh-CN.cliff"] = CliffDiagnosticCodes.RequiredField,
            ["missing-namespace.zh-CN.cliff"] = CliffDiagnosticCodes.RequiredField,
            ["missing-source-language.zh-CN.cliff"] = CliffDiagnosticCodes.RequiredField,
            ["missing-source.zh-CN.cliff"] = CliffDiagnosticCodes.RequiredField,
            ["missing-status.zh-CN.cliff"] = CliffDiagnosticCodes.RequiredField,
            ["missing-target-language.zh-CN.cliff"] = CliffDiagnosticCodes.RequiredField,
            ["missing-type.zh-CN.cliff"] = CliffDiagnosticCodes.RequiredField,
            ["old-entry-marker.zh-CN.cliff"] = CliffDiagnosticCodes.UnknownField,
            ["reviewed-without-target.zh-CN.cliff"] = CliffDiagnosticCodes.TargetRequired,
            ["unbalanced-icu.zh-CN.cliff"] = CliffDiagnosticCodes.IcuBraceBalance,
            ["unclosed-string.zh-CN.cliff"] = CliffDiagnosticCodes.Syntax,
            ["unknown-entry-key.zh-CN.cliff"] = CliffDiagnosticCodes.UnknownField,
            ["unknown-escape.zh-CN.cliff"] = CliffDiagnosticCodes.InvalidString,
            ["unknown-key.zh-CN.cliff"] = CliffDiagnosticCodes.UnknownField
        };

        foreach (string path in Directory.EnumerateFiles(Path.Combine(root, "invalid"), "*.cliff"))
        {
            string name = Path.GetFileName(path);
            Assert.True(expected.ContainsKey(name), $"Unexpected invalid fixture '{name}'.");
            string? expectedCode = expected[name];
            string detail;
            bool matched;

            try
            {
                CliffDocument document = Cliff.Load(path);
                var errors = Cliff.Validate(document)
                    .Where(diagnostic => diagnostic.Severity == CliffSeverity.Error)
                    .ToList();
                detail = string.Join("; ", errors.Select(error => error.Code));
                matched = expectedCode is not null &&
                          errors.Any(error => error.Code == expectedCode);
            }
            catch (CliffFormatException exception)
            {
                detail = $"{exception.Code ?? "(none)"}: {exception.Message}";
                matched = expectedCode is null
                    ? exception.Message.Contains("bare CR", StringComparison.Ordinal)
                    : exception.Code == expectedCode;
            }

            Assert.True(
                matched,
                $"{name}: expected '{expectedCode ?? "bare CR"}', got {detail}.");
        }
    }

    [Fact]
    public void Specification_examples_validate_without_errors()
    {
        if (!FixtureLocator.RequireOrSkipExamples(out string root))
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(root, "*.cliff", SearchOption.AllDirectories))
        {
            CliffDocument document = Cliff.Load(path);
            CliffDiagnostic[] errors = Cliff.Validate(document)
                .Where(diagnostic => diagnostic.Severity == CliffSeverity.Error)
                .ToArray();

            Assert.True(
                errors.Length == 0,
                $"{Path.GetFileName(path)}: {string.Join("; ", errors.Select(error => error.Message))}");
        }
    }

    [Fact]
    public void Tolerant_mode_reproduces_the_strict_model_for_valid_fixtures()
    {
        if (!FixtureLocator.RequireOrSkip(out string root))
        {
            return;
        }

        foreach (string path in Directory.EnumerateFiles(Path.Combine(root, "valid"), "*.cliff"))
        {
            string text = File.ReadAllText(path);
            CliffDocument strict = Cliff.Parse(text);
            CliffDocument tolerant = Cliff.ParseTolerant(text);

            Assert.Equal(Cliff.Serialize(strict), Cliff.Serialize(tolerant));
            Assert.Empty(tolerant.Repairs);
        }
    }
}
