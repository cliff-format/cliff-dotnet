# MSBuild integration

`CliffFormat.MSBuild` generates RESX files from CLIFF documents during a .NET
build. It is a build-only package; reference it with `PrivateAssets="all"`.

## Setup

```xml
<ItemGroup>
  <PackageReference Include="CliffFormat.MSBuild" Version="1.0.0" PrivateAssets="all" />
</ItemGroup>

<ItemGroup>
  <CliffResource Include="Localization/**/*.cliff" BaseName="Settings" />
</ItemGroup>
```

Each `CliffResource` item may set `BaseName`. When it is absent, the task uses
the document clan. The task validates each document; validation and parse
errors fail the build at the `.cliff` file and line.

## Output

| Property | Default | Meaning |
| --- | --- | --- |
| `CliffResxOutputPath` | `Resources` | Directory that receives the `.resx` files |
| `CliffResxKeyStyle` | `canonical` | `canonical` or `entry` |
| `CliffResxIncludeComments` | `true` | Write metadata comments |

The generated `.resx` files are added to `EmbeddedResource` after generation,
so the first build includes them without a second build. A file is rewritten
only when its content changed, so an unchanged source does not touch the
generated timestamp or force resource regeneration.

The target runs before `AssignTargetPaths`, which is required for the
resource manifest names and satellite assemblies to be correct.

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

- The task generates files into the project directory by default. Add the
  output directory to `.gitignore` if it is generated only during the build.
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
