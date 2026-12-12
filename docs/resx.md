# RESX export

`CliffFormat.Converters` exports a CLIFF document as .NET resource files:
one neutral `.resx` for the source language and, when the target language
differs, one culture-specific `.resx` for the target language.

This is the build-time integration path for .NET. The CLIFF file remains the
source of truth; the `.resx` files are generated delivery artifacts.

## Mapping

| CLIFF | RESX |
| --- | --- |
| `source` | value in the neutral file |
| `target` | value in the target-culture file |
| canonical ID | `data/@name`, by default |
| `type`, `emotion`, `status`, `context`, `max-width`, `reference`, `reviewer` | `comment` |
| `source-language` | neutral file culture |
| `target-language` | target file culture |

Entries without a target are omitted from the target-culture file. The .NET
resource fallback then uses the neutral value, which is the correct behavior
for an untranslated entry.

## File names

The default base name is the header clan. For a document with clan `settings`,
target language `zh-CN`:

```text
settings.resx
settings.zh-CN.resx
```

Use `--base-name` to choose a name that matches the marker class used with
`IStringLocalizer<T>`. For a class `MyApp.Settings` and
`ResourcesPath = "Resources"`, generate `Resources/Settings.resx` and
`Resources/Settings.zh-CN.resx`.

## Roles

A single export writes both sides by default. Set `ResxExportOptions.Role` to
`Neutral` or `Target` when a build writes each culture once:

```csharp
ResxExporter.Export(sourceDocument, new ResxExportOptions
{
    Role = ResxExportRole.Neutral,
});

ResxExporter.Export(targetDocument, new ResxExportOptions
{
    Role = ResxExportRole.Target,
});
```

`Target` produces no file when the document's target language equals its
source language. The MSBuild task uses these roles to build one consistent
neutral file and one file per target language.

## CLI

```bash
cliff-format export zh-CN/settings.cliff \
  --format resx \
  --output Resources \
  --base-name Settings
```

Options:

- `--key-style canonical` (default): key is
  `namespace.clan.group-path.entry-id`.
- `--key-style entry`: key is the entry ID alone. This is shorter but can
  collide across groups; the exporter fails instead of overwriting a value.
- `--no-comments`: omit the metadata comment.
- `--output <dir>`: destination directory; created when missing.

For automatic generation during a build, see [msbuild.md](msbuild.md).

## ASP.NET Core

Generate the files under the configured resource directory:

```csharp
public sealed class Settings { }

builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");

public sealed class HomeController(IStringLocalizer<Settings> localizer) : Controller
{
    public IActionResult Index() =>
        Content(localizer["demo.settings.video.resolution"]);
}
```

`AddLocalization`, `RequestLocalizationMiddleware` and the satellite assembly
build are standard .NET; the exporter only produces the `.resx` input.

## Import

The reverse direction reads a neutral `.resx` and an optional target-culture
`.resx` into a CLIFF document:

```bash
cliff-format import Resources/Settings.resx \
  --target Resources/Settings.zh-CN.resx \
  --output zh-CN/settings.cliff \
  --namespace demo --clan settings \
  --source-language en-US --target-language zh-CN
```

The neutral value becomes `source`, the target value becomes `target`, and
the metadata comment restores `type`, `status`, `context`, `emotion`,
`max-width`, `reference` and `reviewer` where present.

Key handling:

- `--key-style canonical` (default) treats `namespace.clan.group.entry` as
  the key: the last segment is the entry ID and the middle segments are the
  group path.
- `--key-style entry` puts every key in `--group` (default `main`).
- Invalid CLIFF names are normalized with a warning; duplicate IDs receive a
  numeric suffix. Target-only keys are reported and ignored.
- Entries with a target default to status `translated`; entries without one
  default to `initial`. `--status` overrides both.

## Limitations

- `IStringLocalizer` formats arguments with `string.Format`, which understands
  `{0}` and `{1}`, not ICU `{count, plural, ...}`. ICU payloads are preserved
  verbatim in the RESX value, but a standard `IStringLocalizer` will not
  evaluate them. Use `CliffFormat.I18n` for ICU-aware rendering; see
  [i18n.md](i18n.md).
- `.resx` comments are for tools and reviewers. The .NET runtime ignores them.
- The exporter validates the document by default. Invalid documents produce
  diagnostics and `ExportToDirectory` refuses to write files.
