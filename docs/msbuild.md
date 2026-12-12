# MSBuild integration

`CliffFormat.MSBuild` generates RESX files from CLIFF documents during a .NET
build. It is a build-only package; reference it with `PrivateAssets="all"`.

## Setup

```xml
<ItemGroup>
  <PackageReference Include="CliffFormat.MSBuild" Version="1.2.0" PrivateAssets="all" />
</ItemGroup>

<ItemGroup>
  <CliffResource Include="Localization/**/*.cliff" BaseName="Settings" />
</ItemGroup>
```

Each `CliffResource` item may set `BaseName`. When it is absent, the task uses
the document clan. Documents that share a base name form one translation set;
validation and parse errors fail the build at the `.cliff` file and line.

## Output

| Property | Default | Meaning |
| --- | --- | --- |
| `CliffResxOutputPath` | `Resources` | Directory that receives the `.resx` files |
| `CliffResxKeyStyle` | `canonical` | `canonical` or `entry` |
| `CliffResxIncludeComments` | `true` | Write metadata comments |
| `CliffResxLogicalNamePrefix` | empty | Manifest-resource prefix, for example `$(RootNamespace).Resources` |
| `CliffResxRemoveStale` | `false` | Delete `.resx` files in the output directory that this build did not generate |

The generated `.resx` files are added to `EmbeddedResource` after generation,
so the first build includes them without a second build. A file is rewritten
only when its content changed, so an unchanged source does not touch the
generated timestamp or force resource regeneration.

The target runs before `AssignTargetPaths`, which is required for the
resource manifest names and satellite assemblies to be correct.

## Multiple languages

All `CliffResource` items that share a `BaseName` form one translation set. The
task writes the neutral RESX from the source-language document and one target
RESX from each other document. It validates the set before writing: missing
keys, source drift, duplicate target languages and placeholder differences are
errors. A single document whose target language differs from its source is
still valid and produces both files.

With more than one language, generate into the intermediate directory and set
the manifest prefix explicitly. `LogicalName` keeps the runtime base name
stable even though the files no longer live under `Resources/`:

```xml
<PropertyGroup>
  <CliffResxOutputPath>$(BaseIntermediateOutputPath)$(Configuration)\CliffResources</CliffResxOutputPath>
  <CliffResxLogicalNamePrefix>$(RootNamespace).Resources</CliffResxLogicalNamePrefix>
  <CliffResxRemoveStale>true</CliffResxRemoveStale>
</PropertyGroup>
```

`CliffResxRemoveStale` is opt-in because an output directory may also hold
hand-written resources. Enable it only when the directory is owned by the
build.

## Example

```xml
<PropertyGroup>
  <CliffResxOutputPath>Resources</CliffResxOutputPath>
  <CliffResxKeyStyle>canonical</CliffResxKeyStyle>
  <CliffResxIncludeComments>true</CliffResxIncludeComments>
</PropertyGroup>
```

With `RootNamespace` `MyApp` and a marker class `MyApp.Settings`, the generated
`Resources/Settings.resx` is available through `IStringLocalizer<Settings>`
after `AddLocalization(options => options.ResourcesPath = "Resources")`.

## Limitations

- The task writes to `Resources` by default. For generated-only output, point
  `CliffResxOutputPath` at the intermediate directory and set
  `CliffResxLogicalNamePrefix`; see [Multiple languages](#multiple-languages).
- The task targets `netstandard2.0` and bundles `CliffFormat` and
  `CliffFormat.Converters`, so the same package works in Visual Studio's
  .NET Framework MSBuild and in `dotnet build`; the libraries are also listed
  as dependencies.
- ICU payloads are preserved in RESX but are not evaluated by
  `IStringLocalizer`. Use `CliffFormat.I18n` for ICU-aware rendering; see
  [i18n.md](i18n.md).

## Code-first authoring

`CliffFormat.MSBuild` turns existing CLIFF documents into RESX. To derive the
CLIFF documents from C# declarations instead, run `cliff-format sync` before
`CoreCompile`; see [authoring.md](authoring.md) for the attributes, the tool
manifest and the target.
