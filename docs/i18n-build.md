# Typed keys and build integration

`CliffFormat.I18n.Generators` is a Roslyn generator and analyzer. It reads
`.cliff` files as compiler additional files and emits strongly typed key
constants. An analyzer reports string keys that do not exist in the catalog.

The package is build-only; reference it with `PrivateAssets="all"`.

## Setup

~~~xml
<ItemGroup>
  <PackageReference Include="CliffFormat.I18n" Version="1.1.0" />
  <PackageReference Include="CliffFormat.I18n.Generators" Version="1.1.0" PrivateAssets="all" />
</ItemGroup>
~~~

By default the package adds `Localization/**/*.cliff` as additional files. To
choose the inputs explicitly, declare `CliffTranslation` items:

~~~xml
<ItemGroup>
  <CliffTranslation Include="Strings/**/*.cliff" />
</ItemGroup>
~~~

The generated file is named `CliffKeys.g.cs`.

## Generated keys

For `Localization/zh-CN/settings.cliff` with namespace `demo`, clan
`settings`, group `video` and entry `resolution`:

~~~csharp
namespace CliffFormat.Generated
{
    public static class CliffKeys
    {
        public const string DemoSettingsVideoResolution = "demo.settings.video.resolution";

        public static class Settings
        {
            public static class Video
            {
                public const string Resolution = "demo.settings.video.resolution";
            }
        }
    }
}
~~~

Use the constants instead of hand-written strings:

~~~csharp
var t = i18n.Scope("demo", "settings");
string label = t[CliffKeys.Settings.Video.Resolution].Render();
~~~

## Analyzer

The analyzer checks literal keys on `CliffScope` indexers and on
`CliffScope.Render` calls. It accepts canonical IDs, colon and slash forms, and
unique suffixes. Unknown keys are reported as `CLF1001`:

~~~text
warning CLF1001: The key 'missing.key' does not match any entry in the CLIFF catalog
~~~

The check only runs when at least one `.cliff` additional file is present.
Generated code is not analyzed.

## Options

| Property | Default | Meaning |
| --- | --- | --- |
| `CliffI18nNamespace` | `CliffFormat.Generated` | Namespace of the generated catalog |
| `CliffI18nClassName` | `CliffKeys` | Name of the generated class |
| `CliffI18nNestedClass` | `true` | Emit nested group classes next to flat constants |
| `CliffI18nDefaultTranslationPath` | `Localization/**/*.cliff` | Default additional-file glob |

~~~xml
<PropertyGroup>
  <CliffI18nNamespace>MyApp.Localization</CliffI18nNamespace>
  <CliffI18nClassName>Keys</CliffI18nClassName>
</PropertyGroup>
~~~

## Build behavior

- Keys are generated from the `.cliff` files that MSBuild passes as
  `AdditionalFiles`.
- The generator deduplicates canonical IDs across languages, so a translation set
  produces one constant per ID.
- The analyzer resolves keys against the same files; it does not read the
  generated class.
- The generator and analyzer parse `.cliff` files themselves: they do not
  reference `CliffFormat` or load runtime assemblies into the compiler process.
  The package declares a dependency on `CliffFormat.I18n` so the runtime is
  restored with it.

## Limits

- Only the header, group paths and entry IDs are read. The generator does not
  validate the rest of the document; use the CLI or `Cliff.Validate` for that.
- This package does not read C# declarations. Use `CliffFormat.Authoring` and
  `cliff-format sync` to derive CLIFF from `[CliffMessage]` declarations, then
  let this generator read the produced files; see [authoring.md](authoring.md).
- Malformed files report `CLF2001` and contribute no keys.
