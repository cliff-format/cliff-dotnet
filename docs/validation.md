# Validation

`Cliff.Validate` checks a document; `Cliff.ValidateProject` checks several
documents together. Parsing and validation are separate so callers can inspect
a document before deciding whether to build it.

## Options

| Option | Default | Effect |
| --- | --- | --- |
| `CheckWidth` | `false` | Reports targets wider than `max-width` as warnings; opt-in |
| `CheckStyle` | `false` | Reports style-guide deviations as warnings |
| `CheckLayout` | `false` | Promotes layout mismatches from warnings to errors |
| `IcuArguments` | empty | Representative values for ICU placeholders during width checks |

Layout mismatches are always reported when `document.Path` is known; the option
only changes the severity. Width and style are opt-in. Header
diagnostics carry the header field's line when the document was parsed; a
programmatically built header reports no line instead of a misleading line 1.

```csharp
var diagnostics = Cliff.Validate(document, new CliffValidateOptions
{
    CheckWidth = true,
    CheckStyle = true,
    CheckLayout = true,
});

if (diagnostics.HasErrors())
{
    // fail the build
}
```

## Display width

Width is counted in rendered cells, not characters: East Asian Wide/Fullwidth
characters are 2, combining marks and variation selectors are 0, and an emoji
ZWJ sequence counts as one 2-cell glyph. Examples:

| Text | Cells |
| --- | --- |
| `分辨率` | 6 |
| `OK` | 2 |
| `OK 分辨率` | 9 |
| `👩‍💻` | 2 |
| `e` + U+0301 | 1 |

`max-width` is inherited from the group and overridden by the entry. For ICU
payloads the check measures the longest rendered variant: plural and select
branches, and MF2 `.match` variants, are evaluated separately instead of
counting the message syntax. Placeholders use the value from `IcuArguments`
when present and otherwise occupy one cell. A width violation is a warning
when `CheckWidth` is enabled; it does not fail validation.

## ICU syntax

Besides brace balance, the validator rejects empty placeholders, unknown
argument types, plural/select branches without `other`, invalid plural
selectors, and MF2 `.match` blocks without a `*` fallback. These findings use
`cliff.icu.malformed`; brace imbalance keeps `cliff.icu.brace-balance`.

## Style

Style warnings cover the machine-checkable rules of the
[style guide](https://github.com/cliff-format/cliff/blob/main/style/README.md):
identifier shapes (kebab-case or PascalCase, not mixed), trailing `,` / `;`
terminators, and `key = value` field separators. These are warnings even when
style checking is enabled.

## Layout

The layout check compares `document.Path` with the header:

- folder layout: `<target-language>/<clan>.cliff`;
- flat layout: `<clan>.<target-language>.cliff`;
- a file that matches neither shape is not checked.

When both candidates exist, both are checked; `ja-JP/settings.zh-CN.cliff`
reports the folder file-name mismatch and the flat language mismatch.

The header is authoritative. A mismatch is a warning by default and an error
when `CheckLayout` is enabled.

## Cross-file canonical IDs

```csharp
var diagnostics = Cliff.ValidateProject(documents);
```

The canonical ID is `namespace.clan.group-path.entry-id`. A collision across
documents with the same target language is an error, matching the
specification's project-level uniqueness recommendation. The same canonical ID
is expected in the `zh-CN` and `ja-JP` files; those are different language
projects, not a collision.

## Glossary and lexical checks

A glossary with a non-term `type` produces a warning, and a glossary entry
without `target` produces a warning while its status is `initial`. A standard
document without any entry is an error. `Validate` also rechecks names,
language tags and group paths, so programmatically built documents are
validated before serialization.

## Diagnostic categories

Every `CliffDiagnostic` and `CliffFormatException` exposes a `Category` in the
vocabulary shared with `cliff-python` and `cliff-js`: `syntax`, `semantic`,
`vocabulary`, `icu`, `id`, `extension`, `warning`, `correction` or `style`. The
stable `Code` is more specific; use it for programmatic filtering and the
category for cross-implementation reporting.

## Glossary merge

`CliffGlossaryMerger.Merge` merges a produced glossary into an existing one
without mutating either input:

```csharp
var result = CliffGlossaryMerger.Merge(existing, produced);

foreach (var diagnostic in result.Diagnostics)
{
    Console.WriteLine(diagnostic);
}
```

New entries are added, unreviewed entries may be updated, and an entry whose
existing status is `reviewed` or `final` is kept when the proposal differs.
Conflicts are warnings with code `cliff.glossary.merge`.

## Translation sets

```csharp
var diagnostics = Cliff.ValidateTranslationSet(documents);
```

This adds multi-language checks on top of per-document validation: missing keys,
source drift, duplicate target languages and placeholder differences. See
[generators.md](generators.md).

## CLI

```bash
cliff-format validate zh-CN/settings.cliff --style
cliff-format validate zh-CN/settings.cliff --check-width
cliff-format validate zh-CN/settings.cliff --check-layout
```

`validate` accepts multiple files and checks them as one project, so cross-file
canonical collisions are reported too. Width is off by default; `--check-width`
reports width violations as warnings, and `--no-check-width` turns the check off
again.
