# Changelog

All notable changes to this project are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `CliffDiagnostic.Category` and `CliffFormatException.Category` expose the shared
  `syntax`/`semantic`/`vocabulary`/`icu`/`id`/`extension`/`warning`/`style`
  vocabulary used by `cliff-python` and `cliff-js`.
- A CLI integration test project covering exit codes, help, tolerant reporting,
  width toggling and import validation.
- CliffDiagnosticCodes.UnsupportedFeature ("cliff.converter.unsupported") and a
  warning when a PO file contains plural forms the converter ignores.
- XLIFF "state" is written and read, so a CLIFF status survives a 2.0 round trip.

### Changed

- Public collection results are read-only wrappers (`Cliff.Validate`, `CliffVersion.Supported`,
  `CliffGroup.GetEffectiveEmotions`, `CliffGlossaryMergeResult.Diagnostics` and
  `CliffFormatException.Repairs`) so callers cannot mutate the library's backing collections.
- Public parsing entry points validate their `text` argument at the API boundary.
- Width checks are opt-in (`CheckWidth`, `--check-width`) and report a warning, matching
  `cliff-python` and `cliff-js`; a width overflow no longer fails validation or a build.
- Extension fields no longer accept a continuation line; a string continuation in an extension is
  a syntax error in every implementation.
- An extension list accepts strings, integers, names and language tags, and a repeated extension
  field is rejected instead of concatenated.
- `status: initial` with a target emits a warning, matching the other implementations.
- Layout validation checks the folder and flat candidates when both exist, so a file such as
  `ja-JP/settings.zh-CN.cliff` reports both mismatches.
- A tolerant empty identifier (`<>` or `[]`) normalizes to the scope fallback name and reports
  `name-normalized`, matching the other implementations.
- A duplicate entry id produces one diagnostic carrying both lines and both canonical IDs instead
  of two diagnostics.
- The serializer omits an empty `source` instead of writing `source: ""`.
- Missing-version-line errors use the syntax code; a document with a 1.1-only construct in a
  1.0-declared file still validates under the 1.1 grammar, which is documented in
  `docs/conformance.md`.
- CI fails when the pinned conformance inputs are missing
  (CLIFF_REQUIRE_FIXTURES=1). The suite now asserts the fixture inventory, all
  four layout fixtures, and the intended error class of every invalid fixture.
- The CLI accepts --no-check-width, supports --help after every command, and
  reports a missing import target language as a usage error.
- Converter and generator output uses LF on every host, and the RESX exporter
  leaves an identical file untouched.
- Cliff.Load checks the configured byte limit before reading the file.
- Cliff.Validate reports header diagnostics at the field's line instead of
  line 1.
- A repeated field reports cliff.field.duplicate.

### Fixed

- RESX metadata comments escape ";" and the backslash, so a source, context,
  reviewer or reference that contains metadata-looking text no longer injects
  fields on import.
- The Android converter writes cliff-key and cliff-status XML comments, so
  canonical IDs and statuses survive a round trip instead of growing on each
  import.
- CliffSerializer quotes an extension value that is not valid CLIFF and rejects a
  non-x- extension key instead of emitting an unparseable document.
- Tolerant parsing reports the name-normalized repair for whitespace around an
  entry id and repairs extra whitespace in the version line.
- The C# catalog generator no longer emits a double carriage return on Windows.

## [1.0.0] - 2026-12-11

The first stable release. Package versions 1.0.0 implement CLIFF 1.0 and 1.1.

### Added

- Machine-frozen public API: Microsoft.CodeAnalysis.PublicApiAnalyzers and
  checked-in PublicAPI.Shipped.txt files for every shipped assembly. A public
  surface change that is not declared in the API file fails the build.
- Conformance tests for the specification examples and for the Appendix C
  superset and serialization guarantees.
- Pinned cliff-test and CLIFF specification revisions in CI and the release
  workflow.
- ICU-aware max-width checks: the longest plural/select/MF2 match variant is
  measured instead of the message syntax. Placeholder arguments use the
  documented representative values.
- Cumulative resource-limit checks across string and list continuation lines,
  and string-length checks on list items and extension values.
- Global unpaired-surrogate rejection and ICU brace checks for version,
  dependency, reference and extension strings.
- Duplicate entry-ID diagnostics now report both conflicting canonical IDs.
- Tolerant parsing keeps every applied repair on `CliffFormatException.Repairs`
  when the document is rejected; the CLI prints them before the error.
- `CliffValidateOptions.IcuArguments` supplies representative ICU values, and
  malformed ICU expressions are reported as `cliff.icu.malformed`.
- `CliffGlossaryMerger.Merge` merges produced glossaries without overwriting
  `reviewed` or `final` entries and reports conflicts.
- Converter interop tests cover hand-authored XLIFF 2.1, gettext PO, Fluent,
  Android and Apple `.strings` inputs; XLIFF/PO no longer invent a target for
  untranslated entries.
- A public API approval test verifies the shipped baselines and package
  validation setting.

### Changed

- CliffFormat, CliffFormat.Converters, CliffFormat.Cli,
  CliffFormat.Generators and CliffFormat.MSBuild release at 1.0.0.
- API compatibility policy and release documentation now describe the frozen
  baseline and the pinned conformance inputs.
- Public collection properties use `Collection<T>`, and extension maps use
  `IDictionary<TKey, TValue>`, instead of concrete list and dictionary types;
  `CliffFormatException` has the conventional parameterless constructor and
  `CliffVersion` defines the comparison operators required by
  `IComparable<T>`, following the Framework Design Guidelines.

### Initial implementation

- Initial .NET solution with `CliffFormat`, `CliffFormat.Converters`,
  `CliffFormat.Cli`, unit tests and the conformance test harness.
- Package metadata, CI and the NuGet trusted-publishing workflow.
- `CliffVersion`, `CliffIdentifier`, `CliffString` and the initial document model.
- Strict parser and semantic validator, including header, section, entry, field,
  list, continuation and terminator handling.
- `Cliff.Parse`, `Cliff.Load` and `Cliff.Validate` with configurable resource
  limits and line-numbered `CliffFormatException` diagnostics.
- `cliff-format validate` now validates files and exits nonzero on errors.
- `CliffFormat.Converters.ResxExporter`: neutral and target-culture RESX
  export with canonical or entry-ID keys, metadata comments and XML escaping.
- `cliff-format export --format resx` with `--output`, `--base-name`,
  `--key-style` and `--no-comments`.
- `CliffFormat.MSBuild`: a build-only package that generates `.resx` files
  from `CliffResource` items before `AssignTargetPaths` and adds them to
  `EmbeddedResource`.
- `Cliff.Serialize`: canonical CLIFF output that preserves the declared 1.0
  or 1.1 version, quotes strings, writes lists and extensions, and round-trips
  the valid conformance fixtures.
- `CliffFormat.Converters.ResxImporter`: neutral and target-culture RESX to
  CLIFF, with key normalization, comment metadata and target-only diagnostics.
- `cliff-format import` with target file, header, group, type, status and key
  style options.
- Tolerant parsing for the seven Appendix C relaxations, with `CliffRepair`
  records for every change, identifier normalization, collision disambiguation
  and a documented refusal for unrepairable content.
- `Cliff.ParseTolerant` and the CLI `--tolerant` option for `validate` and
  `export`.
- Rendered display-width checks against inherited or entry-level `max-width`,
  including East Asian wide characters, combining marks and emoji ZWJ sequences.
- Style warnings for identifier shapes and trailing terminators, and layout
  warnings with an opt-in error mode.
- `Cliff.ValidateProject` and multi-file CLI validation for cross-file canonical
  ID collisions.
- `CliffTranslationSet` and `Cliff.ValidateTranslationSet` for multi-language
  projects: missing keys, source drift, duplicate target languages and
  placeholder differences.
- `CliffFormat.Converters`: JSON, YAML, CSV, PO, XLIFF, Fluent, Android and iOS
  converters on a common `IResourceConverter` contract.
- `CliffFormat.Generators`: host-neutral C# catalog generation with key
  constants and per-culture dictionaries, plus JSON catalog generation.
- `cliff-format generate` with `csharp` and `json` generators.
- `CliffFormat` and `CliffFormat.Converters` now target `netstandard2.0` and
  `net10.0`; the `CliffFormat.MSBuild` task targets `netstandard2.0` and works
  in Visual Studio's .NET Framework MSBuild as well as `dotnet build`.
- Stricter spec coverage: quoted name/language/integer values are rejected,
  empty variants and emotion lists are handled, width is an error by default,
  glossary type and target warnings follow the spec, standard files require
  at least one entry, ICU checks cover all text fields, and duplicate IDs
  report both lines and the canonical ID.
- `CliffPathResolver` resolves dependency paths inside a project root and
  rejects absolute or escaping paths.
- `CliffGroup.GetEffectiveType`, `GetEffectiveMaxWidth`, `GetEffectiveEmotions`
  and `GetEffectiveContext` expose the inherited values from §9 and §12.2.
- The document model types are mutable classes rather than records; record
  equality was misleading because the collections are mutable.
- Tolerant mode now closes the Appendix C set: missing version lines, tag case
  folding and nested-list flattening are rejected; C.5 is validated before a
  document is returned; namespace and clan normalization and repeated
  extension-field repairs are supported; collision rejection is opt-in.
- Conformance tests for the `valid`, `invalid`, `tolerant`, `layout` and `style`
  fixtures in `cliff-test`.

### Notes

- A runtime `.cliff` loader package is not implemented; the core parser is
  available on `netstandard2.0`.
- Width checks evaluate the longest ICU variant; placeholders use one
  representative cell.
- Game- and framework-specific adapters are intentionally out of scope for this repository.

[Unreleased]: https://github.com/cliff-format/cliff-dotnet/commits/dev
[1.0.0]: https://github.com/cliff-format/cliff-dotnet/releases/tag/v1.0.0
