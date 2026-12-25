<h1 align="center">CLIFF for .NET</h1>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/cliff-format/cliff-dotnet/main/docs/assets/cliff-wordmark-dark.svg">
    <img alt="CLIFF — the Contextual Localization Integrated File Format"
         src="https://raw.githubusercontent.com/cliff-format/cliff-dotnet/main/docs/assets/cliff-wordmark-light.svg"
         width="420">
  </picture>
</p>

<p align="center">
  <a href="https://github.com/cliff-format/cliff-dotnet/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/cliff-format/cliff-dotnet/actions/workflows/ci.yml/badge.svg?branch=main"></a>
  <a href="https://www.nuget.org/packages/CliffFormat"><img alt="NuGet" src="https://img.shields.io/nuget/v/CliffFormat"></a>
  <a href="https://www.nuget.org/packages/CliffFormat"><img alt=".NET Standard 2.0 | .NET 10" src="https://img.shields.io/badge/.NET-netstandard2.0%20%7C%20net10.0-512BD4"></a>
  <a href="https://github.com/cliff-format/cliff/blob/main/spec/cliff-1.2.0.md"><img alt="CLIFF 1.0 | 1.1 | 1.2" src="https://img.shields.io/badge/CLIFF-1.0%20%7C%201.1%20%7C%201.2-2ea043"></a>
  <a href="LICENSE"><img alt="License" src="https://img.shields.io/badge/license-MIT-2ea043"></a>
</p>

---

CLIFF keeps translation context — namespace, clan, group path, entry ID, type,
emotion, width — next to every string, in a line-oriented format that stays cheap
for translators and LLMs alike. **cliff-dotnet** is the .NET implementation of that
format.

## CLIFF 1.2 documents

New documents use `CLIFF 1.2`. Saving a parsed 1.0 or 1.1 document retains its
version. Legacy groups remain independent and each message side keeps its own
interpretation. A native save fails if an edit violates that version's rules.

In 1.2, `format` defaults to `plain`. Set `format: mf1` or `format: mf2` to
interpret both `source` and `target` as patterns. A present empty translation
stays empty. Entries in different groups can share a short ID. Use the complete,
case-sensitive ID when matching translations.

Use `document.Resolve(group, entry)` to read effective metadata after editing.
The resolver includes declared ancestors even when they follow the child.
An ordinary `context` appends text, `context:: "Local"` replaces it and
`context::` clears it. Serialization preserves the local declarations.

Call `Cliff.CheckRenderedWidth` with the cell limit and rendered samples. Supply a
tab size when the output contains tabs. Mark coverage complete only after the
host has exercised every reachable path. A successful sample check covers the
supplied inputs. Deployment checks also require the host's locales, argument
contracts and formatter registry.

## What's new in 1.3.0

New documents use CLIFF 1.2. Declare `format` to use MF1 or MF2. Literal
braces are valid in plain text. Readers retain the original version when
editing older files.

## Changes in 1.2.0

- `CliffFormat.MSBuild` writes one neutral RESX and one target RESX per
  culture from a validated translation set; `CliffResxLogicalNamePrefix` keeps
  manifest names stable when the files live in `obj`.
- `CliffFormat.I18n.Generators` can emit RESX-backed strongly typed accessors
  with `CliffI18nAccessorStyle=resources`.
- `[CliffCatalog]` carries `Title`, `Info`, `Standard` and `Dependencies`.
- `ResxExportOptions.Role`, batch load helpers and builder conveniences reduce
  per-language and per-entry boilerplate.
- Shipped public APIs require XML documentation; selected Framework Design
  Guidelines analyzers run in the build.

See [CHANGELOG.md](CHANGELOG.md) for details.

## Packages

| Package                       | Targets                     | Purpose                                                                                                                |
|-------------------------------|-----------------------------|------------------------------------------------------------------------------------------------------------------------|
| `CliffFormat`                 | `netstandard2.0`, `net10.0` | Data model, strict and tolerant parser, canonical serializer, validator with width/style/layout and cross-file checks. |
| `CliffFormat.Authoring`       | `netstandard2.0`            | Declaration attributes for code-first authoring; `cliff-format sync` derives CLIFF metadata from them.                 |
| `CliffFormat.Converters`      | `netstandard2.0`, `net10.0` | RESX, JSON, YAML, CSV, PO, XLIFF, Fluent, Android and iOS converters.                                                  |
| `CliffFormat.Cli`             | `net10.0`                   | `dotnet tool` package; installs the `cliff-format` command.                                                            |
| `CliffFormat.Generators`      | `net10.0`                   | Host-neutral C# and JSON catalogs for multi-language translation sets.                                                 |
| `CliffFormat.I18n`            | `netstandard2.0`, `net10.0` | Runtime catalog, scoped keys, fallback, authoring builders and ICU MessageFormat 1/2.                                  |
| `CliffFormat.I18n.Generators` | `netstandard2.0` (analyzer) | Roslyn generator for typed keys or RESX accessors, plus an analyzer for unknown keys.                                  |
| `CliffFormat.MSBuild`         | `netstandard2.0`            | MSBuild task that generates RESX files during Visual Studio or `dotnet` builds.                                        |

All packages share version 1.3.0. The core package parses and validates
the conformance fixtures, applies the tolerant repairs of Appendix C, serializes
the valid fixtures, and checks width, style, layout and project-level canonical
ID collisions. The converters, translation-set validation, C#/JSON catalogs, the
runtime catalog, code-first authoring and the MSBuild task are included in the same
release.

## Requirements

| Item                                  | Value                                   |
|---------------------------------------|-----------------------------------------|
| Core, converter and runtime libraries | `netstandard2.0` and `net10.0`          |
| Authoring attributes                  | `netstandard2.0`                        |
| CLI and catalog generators            | `net10.0`                               |
| Roslyn generator and analyzer         | `netstandard2.0`                        |
| MSBuild task                          | `netstandard2.0`                        |
| C# language version                   | 14.0, pinned in `Directory.Build.props` |
| Build SDK                             | .NET 11 SDK, pinned in `global.json`    |

`CliffFormat`, `CliffFormat.Converters` and `CliffFormat.I18n` ship both a
`netstandard2.0` and a `net10.0` assembly. NuGet selects the best match: .NET
Framework 4.6.2+ (4.7.2+ recommended), .NET Core 2.0+ and other
`netstandard2.0` runtimes use the `netstandard2.0` assembly; .NET 10+ uses the
`net10.0` assembly. The CLI and catalog generators target `net10.0` only. The
Roslyn generator and the MSBuild task target `netstandard2.0`.

## Quick start

```csharp
using CliffFormat;

var document = Cliff.Load("settings.zh-CN.cliff");
Console.WriteLine(document.Header.Clan);

foreach (var diagnostic in Cliff.Validate(document))
{
    Console.WriteLine(diagnostic);
}

Console.WriteLine(Cliff.Serialize(document));
```

`Cliff.Parse` enforces the strict syntax. `Cliff.Validate` reports semantic
errors and warnings without throwing; use `diagnostics.HasErrors()` for the
exit condition. `Cliff.Load` reads a UTF-8 file and sets `document.Path`.

## Tolerant parsing

Use `Cliff.ParseTolerant` or `CliffParseOptions { Tolerant = true }` to apply
the seven relaxations of Appendix C. Every repair is recorded:

```csharp
var document = Cliff.ParseTolerant(text);

foreach (var repair in document.Repairs)
{
    Console.WriteLine(repair);
}
```

The CLI exposes the same mode with `--tolerant`:

```bash
cliff-format validate zh-CN/settings.cliff --tolerant
cliff-format export zh-CN/settings.cliff --tolerant --format resx --output Resources
```

Tolerant mode repairs shape, never content: a missing bracketed list, a quoted
tag or key, a repeated field, an identifier that needs normalization, a
differently spelled version line, or a collision gets a documented repair.
Missing data and unknown vocabulary still fail. See [docs/tolerant.md](docs/tolerant.md)
for the relaxation and repair tables.

## Validation

```csharp
var diagnostics = Cliff.Validate(document, new CliffValidateOptions
{
    CheckWidth = true,
    CheckStyle = true,
    CheckLayout = true,
});

var projectDiagnostics = Cliff.ValidateProject(documents);
```

Width checks use rendered display cells, style checks are warnings, and
`ValidateProject` reports canonical IDs duplicated across files. See
[docs/validation.md](docs/validation.md).

## Translation sets and catalogs

For a multi-language project, one document per target language shares the same
canonical IDs:

```bash
cliff-format generate Localization/*/*.cliff \
  --generator csharp \
  --namespace Demo.Localization \
  --class-name ModStrings \
  --output obj/ModStrings.g.cs
```

`Cliff.ValidateTranslationSet` checks missing keys, source drift, duplicate
target languages and placeholder differences. The generated C# catalog is
host-neutral: culture names stay BCP 47 strings, and a game/mod adapter maps
them to its own enum or API. See [docs/generators.md](docs/generators.md).

## Code-first authoring

Declare keys, source text and metadata in C#. The build writes the CLIFF source
document and generates typed accessors; translators only edit targets:

~~~csharp
using CliffFormat.Authoring;

[CliffCatalog("demo", "settings")]
internal static class Strings
{
    /// <summary>Resolution selector label.</summary>
    [CliffGroup(Type = "label")]
    internal static class Video
    {
        [CliffMessage(MaxWidth = 24)]
        public const string Resolution = "Resolution";
    }
}
~~~

~~~bash
cliff-format sync src/Strings.cs --root Localization --target-language zh-CN \
  --output obj/CliffStrings.g.cs --class-name CliffStrings
~~~

`sync` derives group, type, context, max-width, reference and status, merges
into existing files and preserves translations and reviewed entries. The
generated accessor removes the key from call sites:

~~~csharp
string label = CliffStrings.Video.Resolution("zh-CN");
~~~

See [docs/authoring.md](docs/authoring.md) for the attribute reference, merge
rules and MSBuild wiring.

`[CliffCatalog]` also carries the family header: `Title`, `Info`, `Standard`
and `Dependencies`. They are written to every language document so a
translator receives the family context without a separate README.

## Runtime localization

`CliffFormat.I18n` reads CLIFF directly at run time; there is no RESX step and no
JSON resource layer:

```csharp
using CliffFormat.I18n;

var i18n = new CliffI18n(new CliffI18nOptions
{
    Locale = "zh-CN",
    FallbackLocale = "en-US",
});
i18n.AddFile("Localization/zh-CN/settings.cliff");

var t = i18n.Scope("demo", "settings", "video");
string label = t["resolution"].Render();
```

Entry ID forms, locale and source fallback, metadata, queries and diagnostics are
covered in [docs/i18n.md](docs/i18n.md). The authoring side builds the documents
without writing files at run time:

```csharp
var catalog = new CliffCatalogSetBuilder("demo", "settings", "en-US");
catalog.Group("video", group => group
    .Type("noun")
    .Entry("resolution")
        .Source("Resolution")
        .Target("zh-CN", "分辨率"));

catalog.WriteTo("Localization"); // Localization/en-US/settings.cliff, .../zh-CN/settings.cliff
```

`WriteTo` merges into an existing file and never overwrites `reviewed` or
`final` entries unless the merge options say so.

Reference `CliffFormat.I18n.Generators` to generate typed keys and to have literal
keys checked at compile time:

```csharp
string label = t[CliffKeys.Settings.Video.Resolution].Render();
```

See [docs/i18n-build.md](docs/i18n-build.md) for MSBuild wiring, generator options
and the `CLF1001` diagnostic.

The converter package covers RESX, JSON, YAML, CSV, PO, XLIFF, Fluent,
Android and iOS; see [docs/converters.md](docs/converters.md).

## RESX export

Generate .NET resource files from a CLIFF document:

```bash
cliff-format export zh-CN/settings.cliff --format resx --output Resources --base-name Settings
```

This writes `Resources/Settings.resx` and `Resources/Settings.zh-CN.resx`.
The canonical entry ID is the default resource key; comments carry source,
type, status, context and width. See [docs/resx.md](docs/resx.md) for the
mapping and the `IStringLocalizer<T>` wiring.

To generate the files during a build, reference `CliffFormat.MSBuild` and
declare the sources:

```xml
<PackageReference Include="CliffFormat.MSBuild" Version="1.3.0" PrivateAssets="all" />

<ItemGroup>
  <CliffResource Include="Localization/**/*.cliff" BaseName="Settings" />
</ItemGroup>
```

The task writes to `$(CliffResxOutputPath)` (`Resources` by default) and adds
the generated `.resx` files to `EmbeddedResource`.

When every language is generated from its own document, the task writes the
neutral file once and one target file per culture. Generate into `obj` and keep
the manifest name stable with `CliffResxLogicalNamePrefix`:

```xml
<PropertyGroup>
  <CliffResxOutputPath>$(BaseIntermediateOutputPath)$(Configuration)\CliffResources</CliffResxOutputPath>
  <CliffResxLogicalNamePrefix>$(RootNamespace).Resources</CliffResxLogicalNamePrefix>
  <CliffResxRemoveStale>true</CliffResxRemoveStale>
</PropertyGroup>
```

For a strongly typed runtime, switch the generator from key constants to
`ResourceManager` accessors:

```xml
<PropertyGroup>
  <CliffI18nAccessorStyle>resources</CliffI18nAccessorStyle>
  <CliffI18nResourceBaseName>$(RootNamespace).Resources.{clan}</CliffI18nResourceBaseName>
  <CliffI18nAccessibility>internal</CliffI18nAccessibility>
</PropertyGroup>
```

```csharp
internal static class CliffResources
{
    public static CultureInfo? Culture { get; set; }
    internal static class Settings
    {
        public static string Resolution =>
            GetString("demo.settings.video.resolution");
    }
}
```

See [docs/i18n-build.md](docs/i18n-build.md#resx-accessors).

## RESX import

Migrate an existing `.resx` pair back to CLIFF:

```bash
cliff-format import Resources/Settings.resx \
  --target Resources/Settings.zh-CN.resx \
  --output zh-CN/settings.cliff \
  --namespace demo --clan settings \
  --source-language en-US --target-language zh-CN
```

The neutral value becomes `source`, the target value becomes `target`, and
the exporter's metadata comments restore type, status, context, emotion,
max-width and references. Keys that are not valid CLIFF names are normalized
with a warning; entries with a target default to `translated`, entries without
one to `initial`.

## Build and test

```bash
dotnet restore
dotnet build -c Release
dotnet test -c Release
```

Conformance tests read the fixtures from the sibling `../cliff-test` checkout, or
from `CLIFF_TEST_ROOT` when it is set. When neither exists, fixture discovery is
skipped instead of failing a fresh clone; set `CLIFF_REQUIRE_FIXTURES=1` to turn
a missing checkout into a failure, as CI does.

## Repository layout

```text
src/CliffFormat/               Core model, parser, serializer, validator
src/CliffFormat.Converters/    Optional resource-format converters
src/CliffFormat.Cli/           dotnet tool, command cliff-format
src/CliffFormat.Generators/    C# and JSON catalog generation
src/CliffFormat.I18n/          Runtime catalog, authoring builders and ICU formatting
src/CliffFormat.I18n.Generators/  Typed-key generator and key analyzer
src/CliffFormat.MSBuild/       MSBuild task for build-time RESX generation
tests/CliffFormat.Tests/       Unit tests
tests/CliffFormat.Cli.Tests/   CLI exit-code and command tests
tests/CliffFormat.Conformance.Tests/  cliff-test fixture harness
tests/CliffFormat.I18n.Tests/  Runtime, ICU, builder, generator and analyzer tests
docs/                          Architecture, conformance, API policy, release process
```

## Design

- The core package has no runtime dependencies; third-party dependencies belong to
  `CliffFormat.Converters`.
- `CliffFormat.I18n` depends only on `CliffFormat`; it takes no
  `Microsoft.Extensions.*` dependency, so it works in Unity, Godot and mod hosts.
- The data model follows the specification's JSON-shaped model: one header, an
  ordered list of groups, and ordered entries inside each group.
- Identifiers are preserved exactly as written. No parser lowercases, uppercases or
  kebab-cases an identifier; the identifier is the translation match key.
- Resource limits are explicit and configurable, because CLIFF documents are
  untrusted input.
- Tolerant parsing reports every repair. It never guesses missing data.

## Conformance

The implementation is tested against the pinned `cliff-test` fixtures and the
CLIFF specification examples. See [docs/conformance.md](docs/conformance.md)
for coverage and fixture requirements.

## License

MIT. See [LICENSE](LICENSE).
