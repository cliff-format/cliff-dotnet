# API compatibility policy

CLIFF 1.1 is the format contract; the .NET public API is a separate
compatibility contract.

## 1.0 baseline

The `1.0.0` baseline freezes the public surface. Checked-in PublicAPI files
enforce the surface during every build through
`Microsoft.CodeAnalysis.PublicApiAnalyzers`. Additive changes are allowed in
minor releases; breaking changes require a new major version and a changelog
entry.

## Compatibility rules

- Public API changes follow Semantic Versioning: additive changes in minor
  releases, breaking changes only in a new major version.
- `netstandard2.0` and `net10.0` expose the same public types and members.
  TFM-specific additions are not allowed.
- No public type from `System.*` is exported by a CLIFF assembly.
- Deprecation uses `[Obsolete]` with a replacement message; removal waits for
  the next major version.
- Exceptions, nullable annotations and `Try*` patterns are part of the
  contract.
- The compiler compares the public surface with the approved baseline. An
  intentional change updates the baseline in the same pull request.

## Frozen baseline

Every shipped assembly owns two files:

- `PublicAPI.Shipped.txt` is the approved surface of the current major version.
- `PublicAPI.Unshipped.txt` accepts additive changes for the next release.

The build fails with `RS0016` when a public symbol is not declared and with
`RS0017` when a declared symbol is missing. Both target frameworks compile
against the same files, so a type or member exposed on only one TFM also fails
the build.

For an intentional addition, keep the generated entry in
`PublicAPI.Unshipped.txt`. At release time the entries move to
`PublicAPI.Shipped.txt`. Removing a member is a major-version change and is
recorded with the `*REMOVED*` marker in the unshipped file.

## Review checklist

- Is the name consistent with `group`/`section`, `language`/`culture` and
  `canonical ID`?
- Is a mutable collection exposed as `Collection<T>` instead of `List<T>`?
- Is the result a diagnostic instead of an exception unless the caller chose
  a throwing API?
- Does the API work on both target frameworks?
- Is the behavior covered by a test on the public surface, not only internals?

The PublicAPI files are the approval record; review them together with the
public-surface tests.

## Mutable document model

The document model is an authoring model. The parser and extractors must add
groups, entries, emotions and references, so these properties are mutable
`Collection<T>` values rather than read-only snapshots. This is the one
intentional deviation from the read-only collection preference in the
Framework Design Guidelines; `List<T>` is not exposed in the public API.
