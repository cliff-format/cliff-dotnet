# Architecture

This document describes the internal boundaries of the .NET implementation.
The [CLIFF specification](https://github.com/cliff-format/cliff/blob/main/spec/cliff-1.1.0.md)
remains normative.

## Layers

```text
CliffFormat
├── Lexical     names, tags, strings, versions, limits
├── Model       header, groups, entries, diagnostics
├── Parsing     strict and tolerant readers, repair reporting
├── Writing     canonical serializer
└── Validation  fields, vocabularies, duplicates, ICU, width, style, layout, project IDs

CliffFormat.Converters   depends on core; targets netstandard2.0 and net10.0; owns System.Text.Json and YamlDotNet
CliffFormat.Authoring    attributes and naming helpers; no dependencies; targets netstandard2.0
CliffFormat.I18n         depends on core; runtime catalog, authoring builders and ICU formatting
CliffFormat.I18n.Generators  Roslyn generator/analyzer; self-contained, reads .cliff as additional files
CliffFormat.Generators   depends on core; host-neutral C#/JSON catalogs
CliffFormat.Cli          depends on core, converters, generators, I18n and authoring; owns console I/O and `sync`
CliffFormat.MSBuild      host task; bundles core and converters for the build process
```

The core assembly must not reference `System.Text.Json`, a YAML library, or any
other dependency. Converters own those references. The CLI owns console I/O and
exit codes; it does not reimplement format rules.

`sync` is the one place that turns C# declarations into a `CliffDocument`. It
uses the Roslyn syntax tree only, so it never loads the project, its references
or Unity assemblies. Metadata defaults and status transitions stay in the
scanner and in the existing merge implementation.

## Data model

`CliffDocument` is the root: the declared specification version, one
`CliffHeader`, and an ordered list of `CliffGroup` values. Each group holds its
own metadata and an ordered list of `CliffEntry` values. Order is preserved
because it carries translation context; the serializer must not sort groups or
entries.

Fields are split into two kinds:

- **Typed fields** for the closed vocabulary: language tags, tags, integers,
  lists of strings, and text.
- **Extension fields** (`x-` keys) are kept verbatim and never inherited.
  They are ignored by consumers that do not understand them. The parser stores
  each raw extension value in the owning header, group or entry. The serializer
  preserves a value that is already valid CLIFF and quotes one that is not, so a
  programmatic assignment cannot produce an unparseable document.

The model is deliberately closer to the specification than to a runtime
localization format. Runtime shapes belong to converters.

## Diagnostics

Parsing throws `CliffFormatException` for document-level errors. Validation
returns `CliffDiagnostic` values and does not throw for document-level
problems. Every diagnostic carries a stable code, a severity, and the source
line and column when they exist. Header fields record their source lines in an
internal map, so a header finding points at the field rather than at line 1.

Tolerant parsing must report every repair. A repair that cannot be reported is
not permitted.

## Resource limits

`CliffParseOptions` bounds the document size, line length, decoded string length,
group-path depth, list length, and entry count. All limits are configurable and
apply in strict and tolerant modes. `Cliff.Load` checks the file size before it
reads the file, then the parser checks the decoded text again. String and list
limits are cumulative across continuation lines and repeated tolerant fields. A
limit violation is an error that names the limit and the observed value; it
never truncates silently.

| Limit | Default |
| --- | --- |
| Document bytes | 16 MiB |
| Lines | 1,000,000 |
| Line length | 64 KiB |
| Decoded string | 1 MiB |
| Group path segments | 32 |
| List items | 1,024 |
| Entries | 100,000 |

## Identifier rules

`CliffIdentifier` implements the lexical rule only: `A-Z a-z 0-9 _ -`, at least
one character, never a dot. It does not impose casing, word joining, or a file
naming convention; those are style decisions.
