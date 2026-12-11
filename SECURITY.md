# Security policy

## Supported versions

CLIFF for .NET follows the current release line. Security fixes are made on
`main` and released as a patch version.

| Version | Supported |
| --- | --- |
| 1.x | Yes |

## Reporting a vulnerability

Do not open a public issue for a vulnerability. Use the repository's private
security advisory form:

<https://github.com/cliff-format/cliff-dotnet/security/advisories/new>

Include the affected version, a minimal reproduction, and the impact. We aim to
acknowledge reports within seven days.

## Scope

CLIFF documents are untrusted input. The parser and converters must not evaluate
document content, must enforce the documented resource limits, and must resolve
`dependency` and `reference` paths inside an explicit project root.
