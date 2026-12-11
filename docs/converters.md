# Converters

`CliffFormat.Converters` provides a common `IResourceConverter` contract and
concrete converters for the formats supported by CLIFF 1.1.

```csharp
IResourceConverter converter = new PoResourceConverter();
var result = converter.Read(poText, new ResourceReadOptions
{
    Namespace = "demo",
    Clan = "settings",
    SourceLanguage = "en-US",
    TargetLanguage = "zh-CN",
});

var ftl = converter.Write(result.Document);
```

| Format | Name | One-value semantics |
| --- | --- | --- |
| RESX | `resx` | neutral + target culture files |
| JSON | `json` | flat key/value or metadata + entry objects |
| YAML | `yaml` | same shape as JSON |
| CSV | `csv` | key/source/target/status/type/context columns |
| gettext PO | `po` | `msgid` source, `msgstr` target, `msgctxt` key |
| XLIFF | `xliff` | XLIFF 2.0 export; 2.0 and 1.2 import |
| Fluent | `fluent` | one value; the canonical key is kept in a comment |
| Android | `android` | one value in `res/values/strings.xml` |
| iOS | `ios` | one value in `.strings` |

## Key mapping

Converters use `namespace.clan.group.entry` keys by default. `Read` strips
the configured namespace and clan prefix, then uses the remaining segments as
the group path and entry ID. Invalid names are normalized and reported as
diagnostics; collisions are disambiguated.

`ResourceReadOptions.ValueIsTarget` controls a format with one value. It
defaults to `true`; set it to `false` for source-language resources.

## Interoperability

The converter tests include hand-authored inputs in the syntax produced by
canonical third-party tools: XLIFF 2.1 from a CAT tool, gettext PO, Fluent,
Android `aapt` resources and Apple `.strings`. They check that source and
target survive import and that the result validates as CLIFF.

## Lossiness

- Android resource names cannot contain `.`; the converter writes a sanitized
  name and, when metadata is enabled, a `cliff-key` comment that carries the
  original key. The sanitized name alone does not preserve the group path.
- Fluent, Android and iOS hold one value. The source text is written when an
  entry has no target, and a re-import reads that value as the target, so the
  source language text is not recoverable from the resource file.
- Fluent writes the canonical key as a `# cliff-key:` comment; a file without
  that comment falls back to the Fluent identifier.
- XLIFF import accepts both 2.0 `<unit>` and 1.2 `<trans-unit>` and reads the
  `state` attribute; export writes 2.0 with the CLIFF status as the segment
  `state`. Group nesting is not rebuilt from `<group>`, but the canonical key in
  `unit/@id` carries the group path.
- PO status is a fuzzy-flag subset; arbitrary CLIFF status values are not
  preserved. Plural forms (`msgid_plural`, `msgstr[n]`) are reported as
  `cliff.converter.unsupported` and ignored.
- ICU payloads are stored as text. Fluent and Android consumers may interpret
  braces or percent signs differently.

## CLI

```bash
cliff-format export zh-CN/settings.cliff --format po --output Resources/settings.zh-CN.po
cliff-format import Resources/settings.zh-CN.po --format po \
  --namespace demo --clan settings --target-language zh-CN --output settings.cliff
```

`--format` accepts `resx`, `json`, `yaml`, `csv`, `po`, `xliff`, `fluent`,
`android` and `ios`. `export --no-comments` disables metadata where the
format supports it.
