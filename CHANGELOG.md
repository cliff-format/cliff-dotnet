# Changelog

All notable changes to `cliff-dotnet` are recorded here. Each version lists the features that
changed behaviour, the packaging and documentation work around them, and the notes that matter
to people building against the library.

## 1.1.0 — 2026-12-12

### New Features

- Added `CliffFormat.I18n`, a CLIFF-native runtime catalog. It resolves canonical,
  colon, slash, scoped and unique entry IDs; renders with locale, fallback-locale and
  source-language fallback; and exposes metadata, entry records and stable diagnostics.
- Added `CliffCatalogSetBuilder` and `CliffCatalogBuilder` for explicit, build-time
  authoring. A set builder writes one source document and one document per target
  language; writes merge into existing files and preserve `reviewed` and `final`
  entries.
- Added queries (`Untranslated`, `ByStatus`, `Query`, `StatusCounts`) and the
  `CliffEntryQuery` filter.
- Added `IcuMessageFormat` with dialect detection, text and part output, ICU
  MessageFormat 1 (plural, selectordinal, select, number, date, time, offset, `#`,
  apostrophe quoting and number/date skeletons), and MessageFormat 2 (simple
  patterns, `.input`, `.local`, `.match`, markup and the default functions
  `:string`, `:number`, `:integer`, `:offset`, `:currency`, `:percent`,
  `:unit`, `:date`, `:time` and `:datetime`).
- Added a MessageFormat 2 function registry for custom functions and selectors,
  number and date option handling, most-specific variant selection, multiline
  quoted variants and optional Unicode bidi isolation.
- Added CLDR 49 cardinal and ordinal plural rules for 192 and 45 locale groups with
  language and English fallback.
- Added `CliffFormat.I18n.Generators`, a Roslyn incremental generator that emits flat
  and nested key constants from `.cliff` additional files, and a `CLF1001` analyzer
  that reports literal keys missing from the catalog.
- Added MSBuild props and targets that pass `Localization/**/*.cliff` to the compiler
  and expose the generator options.
- Added `CliffFormat.Authoring`, a `netstandard2.0` package with
  `CliffCatalog`, `CliffGroup` and `CliffMessage` attributes for code-first
  authoring.
- Added `cliff-format sync`: it scans C# declarations with Roslyn syntax, derives
  group, type, context, max-width, reference and status, and merges the result
  into the localization tree without overwriting translations or reviews.
- Added nested catalog accessors to `CSharpCatalogGenerator` (one class per
  group, one key constant and `Get(culture)` accessor per entry).

### Other Changes

- Bumped the shared package version to 1.1.0. The new runtime package targets
  `netstandard2.0` and `net10.0`; the Roslyn components target `netstandard2.0`.
- Added `docs/i18n.md` and `docs/i18n-build.md`, updated the architecture,
  conformance and platform notes, and added the runtime packages to the README.
- Added `docs/authoring.md` and documented `sync` in the README and generator
  docs.
- Added runtime, ICU, authoring, generator and analyzer tests.

### Known limits

- MessageFormat 2 attribute semantics, CLDR-exact compact and unit display names,
  `numberingSystem` and `calendar` are not implemented. Bidi isolation is opt-in.
  Unknown functions report `cliff.i18n.format-error` and the runtime returns the
  input unchanged.
- The runtime catalog is not thread-safe; guard mutations or use one instance per
  thread.

## 1.0.2 — 2026-12-12

### Changed

- Enlarged the package icon so the mark fills more of the card at NuGet display sizes.
- Disabled the symbol package for `CliffFormat.MSBuild`; the task has no PDBs, so the empty
  package was rejected by NuGet.

## 1.0.1 — 2026-12-12

### Changed

- Updated Microsoft.Build.Framework and Microsoft.Build.Utilities.Core to 18.13.1,
  System.Text.Json to 11.0.1, and YamlDotNet to 18.1.1.
- Updated the package icon to a light card with a contrasting border so the mark remains legible
  on light and dark backgrounds.

## 1.0.0 — 2026-12-12

First public release. Package versions 1.0.0 implement CLIFF 1.0 and 1.1.

### New Features

- Added `CliffFormat`, a strict CLIFF 1.0/1.1 parser that rejects exactly what the grammar
  rejects: version lines, headers, sections, entries, fields, lists, continuations, quoted
  strings, escapes, terminators and UTF-8 line endings.
- Added tolerant parsing for the seven relaxations of Appendix C, with a `CliffRepair` record
  for every change and a documented refusal for content that cannot be repaired.
- Added `Cliff.Serialize`, a canonical serializer that preserves the declared 1.0 or 1.1
  version, quotes strings, writes lists and extensions, and round-trips the valid fixtures.
- Added validation for required fields, closed vocabularies, status rules, duplicate IDs,
  layout, style, display width and project-level canonical ID collisions.
- Added ICU-aware validation and width checks: brace balance, placeholder structure,
  plural/select/MF2 variants and representative argument values.
- Added configurable resource limits for document bytes, lines, line length, decoded strings,
  group path segments, list items and entry count.
- Added `CliffPathResolver`, which resolves dependency paths inside an explicit project root
  and rejects absolute or escaping paths.
- Added `CliffGroup` inheritance helpers for the effective type, width, emotions and context
  defined by §9 and §12.2.
- Added `CliffGlossaryMerger.Merge`, which merges produced glossaries without overwriting
  reviewed or final entries and reports conflicts.
- Added `Cliff.ValidateProject` and `Cliff.ValidateTranslationSet` for cross-file and
  multi-language checks.
- Added `CliffFormat.Converters` with RESX, JSON, YAML, CSV, PO, XLIFF, Fluent, Android and
  iOS converters on a common `IResourceConverter` contract.
- Added RESX export and import with neutral and target-culture files, metadata comments and
  canonical or entry-ID keys.
- Added `CliffFormat.Generators` for host-neutral C# and JSON catalogs.
- Added `CliffFormat.MSBuild`, a build-only package that generates RESX files before
  `AssignTargetPaths` and adds them to `EmbeddedResource`.
- Added the `cliff-format` tool with `validate`, `generate`, `export` and `import` commands,
  including `--tolerant`, `--style`, `--check-width` and `--check-layout`.

### Other Changes

- Froze the public API with Microsoft.CodeAnalysis.PublicApiAnalyzers and checked-in
  `PublicAPI.Shipped.txt` / `PublicAPI.Unshipped.txt` files for every shipped assembly.
- Added the shared diagnostic category vocabulary (`syntax`, `semantic`, `vocabulary`, `icu`,
  `id`, `extension`, `warning`, `style`) to `CliffDiagnostic` and `CliffFormatException`.
- Duplicate entry IDs report both source lines and both canonical IDs.
- Tolerant empty identifiers normalize to the scope fallback and report `name-normalized`.
- Extension values accept strings, integers, names and language tags; repeated extension
  fields are rejected, and continuation lines are not accepted.
- `status: initial` with a target emits a warning; layout validation checks both folder and
  flat candidates; read-only collection results are exposed as wrappers.
- Width checks are opt-in and report warnings, matching `cliff-python` and `cliff-js`.
- The serializer omits an empty `source` and quotes extension values that are not valid CLIFF.
- RESX metadata escaping, Android round-trip metadata and LF output are covered by tests.
- CI and the release workflow pin the `cliff-test` fixtures and CLIFF specification examples
  and fail when those inputs are missing.
- Added the .NET API compatibility policy, conformance coverage, release process and NuGet
  trusted-publishing workflow.
- Added package metadata, README, icon, symbols, SourceLink and package validation.

### For developers

- `CliffFormat` and `CliffFormat.Converters` target `netstandard2.0` and `net10.0`; the CLI and
  generators target `net10.0`; the MSBuild task targets `netstandard2.0` and works with Visual
  Studio and `dotnet build`.
- Build with `dotnet build -c Release` and test with `dotnet test -c Release`.
- Conformance tests read `cliff-test` fixtures from the sibling checkout or `CLIFF_TEST_ROOT`;
  set `CLIFF_REQUIRE_FIXTURES=1` to fail when they are missing.
- Public API changes update the checked-in baseline in the same pull request; breaking changes
  require a new major version.
