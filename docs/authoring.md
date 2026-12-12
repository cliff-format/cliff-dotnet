# Code-first authoring

CLIFF keeps context next to every string. That context does not have to be
typed into a resource file: declare the string in C#, let the build derive the
metadata, and let the generated CLIFF document carry it to translators.

The split is deliberate:

| Content | Owner | Edited by |
| --- | --- | --- |
| key, source, type, group, context, max-width, emotions, reference | C# declaration | programmers |
| title, info, standard, dependencies | `[CliffCatalog]` | programmers |
| target, status, reviewer | CLIFF document | translators and reviewers |
| merge and status transitions | `cliff-format sync` | the build |

The source-language document is a build artifact. Do not edit it by hand; edit
the declaration and run `sync`. Commit the `Localization` tree anyway: it is
the input for translators and for the merge on the next build.

## Install

~~~xml
<PackageReference Include="CliffFormat.Authoring" Version="1.2.0" />
~~~

The package contains the attributes and the naming helpers. It targets
`netstandard2.0` and has no runtime dependencies. The `cliff-format` tool does
the scanning and writing.

## Declare

~~~csharp
using CliffFormat.Authoring;

[CliffCatalog("rider-test", "strings")]
internal static class Strings
{
    /// <summary>Shown when a required dependency mod is missing.</summary>
    [CliffGroup(Type = "sentence")]
    internal static class Notices
    {
        [CliffMessage(MaxWidth = 80)]
        public const string MissingDependency =
            "Missing required dependency:\n{0}\nSubscribe to and enable it on the Steam Workshop, then restart.";

        [CliffMessage(Type = "label", Context = "Button that opens the Workshop page")]
        public const string OpenWorkshop = "Open Workshop";
    }
}
~~~

The build writes:

~~~text
CLIFF 1.1
namespace: rider-test
clan: strings
source-language: en-US
target-language: en-US

[notices]
type: sentence
context: "Shown when a required dependency mod is missing."

<missing-dependency>
source: "Missing required dependency:\n{0}\nSubscribe to and enable it on the Steam Workshop, then restart."
status: initial
max-width: 80
reference: ["src/Strings.cs"]

<open-workshop>
source: "Open Workshop"
type: label
context: "Button that opens the Workshop page"
status: initial
~~~

### Naming

- The catalog namespace and clan come from `[CliffCatalog]`; they are the
  first two canonical ID segments.
- A nested class is a group. `Notices` becomes `notices`; deeper nesting
  joins segments with a dot. `[CliffGroup(Path = "video.advanced")]` overrides
  the derived path and becomes the full path for that class.
- A `const string` field with `[CliffMessage]` is an entry. The member name
  becomes the entry ID in kebab case; `MissingDependency` becomes
  `missing-dependency`. Set `Id` to override.
- Messages must be declared in a nested group class, not directly on the
  catalog.

### Metadata

| CLIFF field | Source |
| --- | --- |
| `type` | `[CliffMessage(Type)]`, then `[CliffGroup(Type)]`, then `CliffCatalog.DefaultType` (`sentence`) |
| `emotion` | explicit `Emotions`; otherwise the type-based default from CLIFF 1.1 §12.2 |
| `context` | `Context`, then the member XML `<summary>`; a group context is inherited by nested groups |
| `max-width` | `MaxWidth` on the message or group; `0` means unset |
| `reference` | the declaration file path, relative to the working directory |
| `status` | derived; `initial` when a language has no target, `translated` when it has one |
| `target` | translators |

Header fields come from `[CliffCatalog]`:

```csharp
[CliffCatalog(
    "rider-test",
    "strings",
    Title = "RiderTest strings",
    Info = "Player-facing text of the mod.",
    Standard = "Use the game's UI terminology.",
    Dependencies = new[] { "../terms/terms.en-US.cliff" })]
```

`Title`, `Info`, `Standard` and `Dependencies` are written to every language
document. `sync` clears them when the declaration no longer sets them.

`CliffMessage.Reviewer` is obsolete. Reviewer belongs to the translation
document, not to the source declaration; `sync` does not copy it.

`reviewed` and `final` are never derived. Only a human review sets them.

## Sync

~~~bash
cliff-format sync src/Strings.cs \
  --root Localization \
  --target-language zh-CN \
  --target-language ja-JP \
  --output obj/CliffStrings.g.cs \
  --class-name CliffStrings
~~~

Options:

| Option | Default | Meaning |
| --- | --- | --- |
| `--root <dir>` | `Localization` | Localization tree; files go to `<root>/<language>/<clan>.cliff` |
| `--target-language <tag>` | existing directories | Add a target language; repeatable |
| `--output <file>` | none | Generate the C# accessor catalog |
| `--catalog-namespace <ns>` | `CliffFormat.Generated` | Namespace of the generated class |
| `--class-name <name>` | `CliffStrings` | Name of the generated class |
| `--prune` | off | Remove entries and groups that are no longer declared |
| `--dry-run` | off | Validate and report without writing |

`sync` scans source files as syntax. It does not load the project, its
references or Unity assemblies. Inputs may be files or directories; `bin` and
`obj` are skipped.

Every declared key is written to every language document. A language without a
translation gets `status: initial` and the runtime falls back to the source
text. A key that exists in one language but not another is a validation error;
a missing translation is not.

### Merge rules

`sync` uses the same merge as `CliffCatalogFile` (see
[i18n.md](i18n.md#merge-rules)):

- a new declaration is added to every language;
- an existing target and its status are kept;
- a changed source updates the entry and moves it to `translated`;
- `reviewed` and `final` entries are kept, and a source change is reported as
  a conflict instead of overwriting the reviewed text;
- an entry that is no longer declared is kept unless `--prune` is used; the
  command reports how many entries it kept.

## Generated accessors

`--output` writes a catalog with one nested class per group and one accessor
per entry:

~~~csharp
namespace RiderTest.Localization
{
    public static class CliffStrings
    {
        public const string SourceLanguage = "en-US";
        public static readonly IReadOnlyList<string> Cultures = ...;

        public static class Notices
        {
            public const string MissingDependencyKey = "rider-test.strings.notices.missing-dependency";
            public static string MissingDependency(string culture) => Get(MissingDependencyKey, culture);
        }

        public static string Get(string key, string culture);
        public static bool TryGet(string key, string culture, out string value);
    }
}
~~~

`Get` falls back from the requested culture to the source language, then
returns the key. The accessor removes the key from call sites:

~~~csharp
string text = CliffStrings.Notices.MissingDependency("zh-CN");
~~~

If the set contains more than one clan, the clan becomes the first nested
class. Culture names remain BCP 47 strings; mapping them to
`SystemLanguage`, an engine enum or `CultureInfo` belongs to the host
adapter.

## Build integration

Use a local tool manifest so every machine and CI job runs the same version:

~~~bash
dotnet new tool-manifest
dotnet tool install CliffFormat.Cli
dotnet tool restore
~~~

Then generate before compilation:

~~~xml
<ItemGroup>
  <CliffSource Include="src/Strings.cs" />
</ItemGroup>

<Target Name="SyncCliff"
        BeforeTargets="CoreCompile">
  <Exec Command="dotnet tool run cliff-format sync @(CliffSource->'&quot;%(FullPath)&quot;', ' ') --root &quot;$(MSBuildProjectDirectory)/Localization&quot; --target-language zh-CN --output &quot;$(IntermediateOutputPath)CliffStrings.g.cs&quot; --class-name CliffStrings" />
  <ItemGroup>
    <Compile Include="$(IntermediateOutputPath)CliffStrings.g.cs" />
    <FileWrites Include="$(IntermediateOutputPath)CliffStrings.g.cs" />
  </ItemGroup>
</Target>
~~~

The target also runs in design-time builds in most setups, so Rider and Visual
Studio usually update completion and Find Usages after a build. If `--output`
points into `obj`, a clean checkout needs one build before IntelliSense sees
the accessors. Commit the generated file instead if that matters; keep it in
sync with a CI check.

The example has no `Inputs`/`Outputs`, so it runs on every build and sees
translated targets. `sync` rewrites only documents whose content changed. If
you add incrementality, include both the declaration files and
`Localization/**/*.cliff`, because the targets feed the generated catalog.

## Limits

- Only literal `const string` initializers are supported. Interpolated
  strings, `nameof`, concatenation and const references are rejected with a
  file and line.
- The source text cannot be computed at run time; dynamic strings still use
  `CliffCatalogSetBuilder` or `CliffI18n`.
- The scanner reads attributes by name. A same-named attribute from another
  library would be treated as a CLIFF declaration.
- One clan maps to one file per language. Two catalogs cannot declare the same
  clan, even with different namespaces.
- Removing or renaming a member is a remove plus add. Existing translations
  stay in the file unless `--prune` is used, and a rename does not migrate
  them.
- Group and entry metadata follow the declaration, including removal of
  `Context`, `MaxWidth` and `Emotions`. `Source`, `Target`, `Status` and
  `Reviewer` are not cleared by metadata updates. `Reviewer` is not written
  from the declaration.
- The command does not watch files. Re-run it, or let the build target run it.
