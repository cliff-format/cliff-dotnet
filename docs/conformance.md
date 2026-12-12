# Conformance

cliff-dotnet implements CLIFF 1.0 and 1.1. The conformance suite is the
authority for the format contract; the public API policy is separate
([api-policy.md](api-policy.md)).

The CI and publish workflows pin the `cliff-test` fixtures and CLIFF
specification examples through `CLIFF_TEST_REF` and `CLIFF_SPEC_REF`. Update
both workflows in the same pull request when moving to new revisions.

## Coverage

| Specification area | Implementation | Tests |
| --- | --- | --- |
| §5 lexical structure, strings, terminators | `CliffParser`, `CliffString` | `CliffParserTests`, `CliffStringTests`, `CliffSpecCoverageTests` |
| §6–§7 syntax, fields, sections, header | `CliffParser`, `CliffHeader` | `CliffParserTests`, `CliffSpecGapTests` |
| §8–§9 entries and inheritance | `CliffEntry`, `CliffGroup` | `CliffModelTests`, `CliffValidatorAdditionalTests` |
| §10 canonical IDs and cross-file uniqueness | `CliffValidator.ValidateProject` | `CliffValidatorAdditionalTests` |
| §11 layout recommendations | `CliffValidator.CheckLayout` | layout fixtures, `CliffConformanceTests` |
| §12 fixed vocabularies | `CliffVocabulary`, `CliffValidator` | `CliffValidatorTests`, valid/invalid fixtures |
| §13 variants and glossary | `CliffHeader.Variant`, `CliffValidator` | `CliffValidatorTests`, glossary fixture |
| §13.2 glossary merge | `CliffGlossaryMerger` | `CliffGlossaryMergerTests` |
| §14 ICU payloads | `CliffValidator.CheckIcu`, `CliffIcuSyntax`, `CliffIcuWidth` | `CliffSpecCoverageTests` |
| §15 display width | `CliffDisplayWidth`, `CliffIcuWidth` | width tests, `CliffSpecCoverageTests` |
| §16 dependencies | `CliffPathResolver` | `PathResolverTests` |
| §17 canonical serialization | `CliffSerializer` | `CliffSerializerTests`, round-trip conformance |
| §19 resource limits | `CliffLimits`, `CliffParseOptions` | `CliffSpecCoverageTests` |
| §20 extension fields | `CliffParser`, `CliffValidator` | `CliffSpecGapTests` |
| Appendix C tolerant parsing | `CliffParser.Tolerant` | tolerant fixtures, `CliffTolerantSpecTests` |
| Converter interoperability | `CliffFormat.Converters` | `ConverterInteropTests`, `Fixtures/Interop` |
| Public API approval | PublicAPI baselines | `PublicApiApprovalTests` |
| Fixture inventory and layout variants | `FixtureLocator` | `FixtureDiscoveryTests`, `CliffConformanceTests` |
| CLI exit codes and commands | `CliApplication` | `CliffFormat.Cli.Tests` |

The conformance project also validates every specification example and checks
that tolerant parsing is a superset of strict parsing (Appendix C.1) and that
its output is accepted by the strict parser (Appendix C.6).

## Run

```bash
dotnet test -c Release
```

Set `CLIFF_TEST_ROOT` to a `cliff-test/tests/fixtures` directory and
`CLIFF_SPEC_ROOT` to a CLIFF specification checkout to use checkouts other
than the sibling directories.

CI sets `CLIFF_REQUIRE_FIXTURES=1`. With it, a missing checkout is a failure
instead of a silent skip; without it, a fresh clone can build and test before
the fixture repositories exist.

## Fixture contract

The suite asserts the fixture inventory it relies on. Every invalid fixture is
checked against one intended error class, so a file rejected for the wrong
reason fails. Adding a fixture to `cliff-test` requires updating the
expectations in the same pull request.

## Version declarations

The version line names the series. Validation applies the 1.1 grammar because
1.1 is a pure relaxation of 1.0, and the serializer preserves the declared line
verbatim. A project that must stay readable by a 1.0-only validator follows the
style guide, which stays inside the 1.0 grammar. A missing version line is
rejected; a differently spelled line is repaired only in tolerant mode.

## Shared behavior with the other implementations

The observable contract is the same as `cliff-python` and `cliff-js`: the same
documents are accepted or refused, tolerant parsing applies only Appendix C and
reports every repair, canonical serialization is stable, width is an opt-in
warning, and ICU width evaluates the longest plural/select/MF2 variant with a
one-cell representative placeholder. Diagnostics expose the same category
vocabulary through `CliffDiagnostic.Category` and `CliffFormatException.Category`.

## Out of scope

- A runtime localization engine; `CliffFormat.I18n` is tested separately and is
  not part of the format conformance suite.
- Game-engine adapters that are not part of the conversion formats.
- Evaluating an ICU message with caller-supplied argument values in the core
  validator; `CliffFormat.I18n` formats messages, while width checks use the
  documented representative values.
