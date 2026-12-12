# Contributing to CLIFF for .NET

This repository is part of the [CLIFF](https://github.com/cliff-format/cliff)
organization. It follows the organization's specification-first workflow and
version-control policy.

## Branches and pull requests

- `main` is the release branch and is protected.
- `dev` is the integration branch and is protected.
- Work branches start from `dev`: `feature/<slug>`, `fix/<slug>`, `docs/<slug>`,
  `test/<slug>`, `refactor/<slug>`, `ci/<slug>`, `build/<slug>` or `chore/<slug>`.
- Open pull requests against `dev`. Release pull requests merge `dev` into `main`
  with a merge commit.

## Commits

Use English Conventional Commits. Do not add an `[AI]` prefix:

```text
feat(core): add strict version-line parsing
```

The subject is imperative, at most 72 characters, and has no trailing period.
Keep one logical change per commit.

## Before opening a pull request

```bash
dotnet restore
dotnet build -c Release
dotnet test -c Release
dotnet format --verify-no-changes
```

Add tests for behavior changes. Parser changes also need the matching fixture in
`cliff-test`; do not change grammar behavior without a fixture that proves it.

The build enforces the checked-in PublicAPI files. Put intentional public
surface additions in the owning project's `PublicAPI.Unshipped.txt`; do not
suppress `RS0016` or `RS0017`. See [docs/api-policy.md](docs/api-policy.md).

## Code style

Follow `.editorconfig` and run `dotnet format` before committing. Write XML
documentation with each tag on its own line and the text on the lines between
the tags:

```csharp
/// <summary>
/// Validates the lexical rules for CLIFF names and tags.
/// </summary>
/// <param name="value">
/// The value to check.
/// </param>
```

Do not put the summary text on the opening tag line.

Missing XML comments on shipped public API are build errors (`CS1591`). Test
projects suppress `CS1591` and `CA1707` in `tests/Directory.Build.props` because
they are not shipped and use descriptive underscored test names.

`.editorconfig` enables the actionable Framework Design Guidelines analyzers:
`CA1001`, `CA1002`, `CA1032`, `CA1040`, `CA1051`, `CA1062`, `CA1063`, `CA1716`,
`CA1720`, `CA1724`, `CA1815` and `CA1819`. Fix the finding or add a
`SuppressMessage` with a specific justification; do not disable the rule.

## Documentation

Documentation is part of the change. Update the README, `docs/` and `CHANGELOG.md`
when behavior, public API or packaging changes. Use the
[Google developer documentation style guide](https://developers.google.com/style)
for comments and prose.

## Releases

Releases are prepared on `dev`, merged to `main` with a merge commit, tagged
`vX.Y.Z` on `main`, and published by the GitHub release workflow. See
[docs/releasing.md](docs/releasing.md).

## License

By contributing, you agree that your contribution is licensed under the MIT
License.
