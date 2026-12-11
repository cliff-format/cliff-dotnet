# Tolerant parsing

Tolerant mode applies the seven relaxations of CLIFF Appendix C and records
every repair. It repairs shape, never content: missing data, unknown keys,
words outside a closed vocabulary and C.5 violations still fail. The parsed
document is validated before it is returned; a violation throws
`CliffFormatException`.

## API

```csharp
var document = Cliff.ParseTolerant(text);

foreach (var repair in document.Repairs)
{
    Console.WriteLine(repair);
}
```

`Cliff.Parse(text, new CliffParseOptions { Tolerant = true })` and
`Cliff.Load(path, options)` select the same mode. Collisions are
disambiguated by default; set `CollisionBehavior = CliffCollisionBehavior.Reject`
to reject the document instead.

When the document is rejected after repairs were applied, the exception keeps
the repairs that came before the error:

```csharp
try
{
    var document = Cliff.ParseTolerant(text);
}
catch (CliffFormatException exception)
{
    foreach (var repair in exception.Repairs)
    {
        Console.WriteLine(repair);
    }
}
```

## CLI

```bash
cliff-format validate zh-CN/settings.cliff --tolerant
cliff-format export zh-CN/settings.cliff --tolerant --format resx --output Resources
```

The CLI prints `exception.Repairs` before the error when tolerant parsing
still fails.

## Relaxations

| Clause | Input | Result | Repair |
| --- | --- | --- | --- |
| C.2.1 | `emotion: objective` | `emotion: [objective]` | `list-shape` |
| C.2.2 | a key twice in one scope | strings concatenate, lists append | `field-repeat` |
| C.2.3 | `status: "final"` | `status: final` | `tag-quote` |
| C.2.4 | `<"save">` | `<save>` | `name-quote` |
| C.2.5 | `<Save & Load>` | `<Save-Load>` | `name-normalized` |
| C.2.6 | `cliff 1.1.0`, `CLIFF  1.1` | `CLIFF 1.1` | `version` |
| C.2.7 | `"status": final` | `status: final` | `name-quote` |

Tag casing is not folded. `status: Final` is a vocabulary error, not a
relaxation. A missing version line and nested lists are also rejected: the
seven entries above are the complete list.

Whitespace around an entry id (`< save >`) is a C.3 normalization, not an
extra relaxation, and it is reported as `name-normalized`. Nothing is silently
trimmed.

## Identifiers

C.3 normalization runs NFKC, replaces whitespace runs and illegal characters
with `-`, collapses hyphens, trims them, and falls back to the scope's name:
`entry`, `group`, `ns` or `clan`. A valid name is never rewritten, including
its case and underscores.

C.4 collisions are disambiguated with `-2`, `-3`, and so on by default; the
repair is reported as `id-collision`. Set `CliffCollisionBehavior.Reject` to
reject instead. Data is never overwritten.

## Refusals

The following remain errors:

- a missing version line;
- tag casing and nested lists;
- a tag word outside the closed vocabulary;
- `</terms>` and other markup that is not an entry marker;
- a quoted key whose unquoted text is not a legal key;
- missing required fields, unknown keys, unclosed strings and invalid escapes;
- missing `source`, `status` or effective `type`, a status/target
  contradiction, and unbalanced or malformed ICU.

These are the C.5 cases: tolerant mode must not invent a document the author
did not write.
