# Releasing to NuGet

The release workflow uses NuGet trusted publishing. It stores no long-lived API
key and requests a short-lived key through GitHub OIDC.

## Versioning

- Package versions follow Semantic Versioning and are independent of the CLIFF
  specification version.
- The workflow reads the version from an annotated tag on `main`:
  `vX.Y.Z` or `vX.Y.Z-prerelease`. Do not use build metadata (`+...`).
- `Directory.Build.props` sets `VersionPrefix` for local builds. The release
  workflow overrides it with the tag value.
- A published version is immutable. Unlist a broken version; do not reuse it.
- `1.0.0` is the first public release.

## First-time setup

1. Create a [nuget.org account](https://learn.microsoft.com/nuget/nuget-org/individual-accounts)
   with a Microsoft account and enable 2FA. The NuGet profile name is
   case-sensitive, cannot be changed, and is the value of `NUGET_USER`.
2. Check the eight package IDs at `https://www.nuget.org/packages/<id>`. If one
   is taken, change `PackageId` before the first release.
3. Create the `cliff-format` organization and add at least two administrators.
   See [organization accounts](https://learn.microsoft.com/nuget/nuget-org/organizations-on-nuget-org).
4. Add a trusted publishing policy on nuget.org. Its fields must match the
   workflow:
   - Package owner: `cliff-format`
   - CI/CD provider: GitHub Actions
   - Repository owner: `cliff-format`
   - Repository: `cliff-dotnet`
   - Workflow file: `publish.yml` (file name only)
   - Environment: `nuget`
   - Scopes: push new packages and new package versions
   - Package glob: `CliffFormat*`

   See [Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing).
5. In GitHub, create the `nuget` environment and add the environment secret
   `NUGET_USER`. Use your personal NuGet profile name, not the organization
   name. Add required reviewers if releases need approval.
6. After the first publish, confirm that the package owner is
   `cliff-format`, then request the `CliffFormat` prefix reservation.

For a private repository, a new policy can be temporarily active for seven
days. Publish within that window, or restart the window from the policy page.

### API key fallback

If OIDC is unavailable, create a push-only API key with a `CliffFormat*` glob
and a short expiry, store it as `NUGET_API_KEY`, and replace the login step:

```yaml
dotnet nuget push "$package" --api-key "${{ secrets.NUGET_API_KEY }}" \
  --source https://api.nuget.org/v3/index.json --skip-duplicate
```

This is a long-lived credential. Restrict the environment and rotate the key.

## Release checklist

1. Update `CHANGELOG.md` on `dev`.
2. Move intentional additions from each `PublicAPI.Unshipped.txt` to
   `PublicAPI.Shipped.txt`.
3. Open and review the release pull request from `dev` to `main`. Merge with a
   merge commit; do not squash.
4. On `main`, create the annotated tag and push it:
   ```bash
   git tag -a v1.0.0 -m "cliff-dotnet 1.0.0"
   git push origin v1.0.0
   ```
5. Publish a GitHub release from the tag. The `pack` job verifies that the tag
   is on `main`, then builds, tests and packs against the pinned conformance
   inputs. The `publish` job waits for the `nuget` environment, obtains the
   short-lived key and pushes every
   `.nupkg` and `.snupkg`.
6. Verify each package on nuget.org for the README, icon, license, repository
   link and symbols. Install it in a clean project and run a smoke test.
7. Update the `cliff-dotnet` row in the CLIFF
   `docs/implementations.md` page.

Before the stable release, publish `1.0.0-rc.1` and verify the owner and package
metadata. A published version cannot be replaced.

## Manual runs

Run `workflow_dispatch` with `dry_run` enabled to build, test and pack without
publishing. A manual run with `dry_run` disabled publishes only from a tag;
runs from a branch stay in dry-run mode.

## Failures

- A failure before the push is safe. Fix the cause and rerun.
- A partial push can leave some packages published. Do not overwrite a package
  that already exists; `--skip-duplicate` makes reruns safe.
  If a package ID/version was never published (for example
  `CliffFormat.MSBuild` was missing after the 1.2.0 push), recover it from the
  existing tag with the `publish-missing` workflow job. If a package was
  published with wrong content or metadata, publish a new patch version.
- A `401` or `403` usually means the trusted publishing policy does not match
  the repository, workflow file or environment, or `NUGET_USER` is not an
  organization member with publish permission.
- A `409` means the version already exists. Do not reuse it.

## Missing package recovery

Run `publish.yml` with `workflow_dispatch` and set:

| Input | Example | Meaning |
| --- | --- | --- |
| `missing_version` | `1.2.0` | Existing tag to publish from |
| `missing_project` | `src/CliffFormat.MSBuild/CliffFormat.MSBuild.csproj` | Project that produces the package |
| `missing_package` | `CliffFormat.MSBuild` | Package ID to push |

The job checks out `v<missing_version>`, packs only that project and pushes the
nupkg with `--skip-duplicate`. Use `symbol_version` for a missing symbol
package. The workflow file must remain `publish.yml`; NuGet trusted publishing
is bound to that file name.

## Symbols and source

The projects set `IncludeSymbols`, `SymbolPackageFormat=snupkg`,
`PublishRepositoryUrl` and `EmbedUntrackedSources`. The release workflow uploads all
`.nupkg` files with `--no-symbols` first. It then uploads only the `.snupkg`
files that contain PDBs. NuGet rejects empty symbol packages.

## After the first release

Set `PackageValidationBaselineVersion` in `Directory.Build.props` to the
released version so the next pack reports unintended API breaks.
