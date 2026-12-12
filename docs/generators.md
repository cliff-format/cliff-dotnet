# Translation sets and catalog generation

A translation set is the multi-language form of a CLIFF project: one document
per target language, sharing the same canonical IDs.

```text
Localization/
├─ en-US/notices.cliff
├─ zh-CN/notices.cliff
├─ ja-JP/notices.cliff
└─ ...
```

Use one clan per file and the recommended layout from the specification.
`CliffTranslationSet.Create` merges the documents into one unit per canonical ID.

## Consistency checks

`Cliff.ValidateTranslationSet` reports:

- a key present in one language but missing from another;
- a source text or source language that differs for the same key;
- two documents for the same target language;
- placeholder sets that differ between source and target, or between targets.

```csharp
var documents = files.Select(Cliff.Load).ToArray();
var diagnostics = Cliff.ValidateTranslationSet(documents);

if (diagnostics.HasErrors())
{
    // fail the build
}
```

Placeholder extraction is brace-based and understands `{0}`, `{name}` and ICU
argument names. It is a consistency check, not an ICU evaluator.

## CLI

```bash
cliff-format generate Localization/*/*.cliff \
  --generator csharp \
  --namespace RiderTest.Localization \
  --class-name ModStrings \
  --output obj/ModStrings.g.cs
```

For JSON:

```bash
cliff-format generate Localization/*/*.cliff \
  --generator json \
  --output obj/cliff-catalog.json
```

## C# output

The C# generator emits a host-neutral catalog:

```csharp
public static class ModStrings
{
    public const string SourceLanguage = "en-US";
    public static readonly IReadOnlyList<string> Cultures = ...;
    public const string KeyRiderTestNoticesMissingDependency = "...";
    public static string Get(string key, string culture);
    public static bool TryGet(string key, string culture, out string value);
}
```

Each culture dictionary is complete: missing targets fall back to the source
language. `Get` falls back from the requested culture to the source language,
then returns the key.

The generated file uses a block-scoped namespace and no C# 10+ syntax, so it can
be compiled by older Unity/mod toolchains. Culture names remain BCP 47 strings;
mapping them to `SystemLanguage` or an engine enum belongs to the host adapter.

### Nested accessors

`sync` generates the catalog with nesting enabled. Each group path becomes a
static class and each entry gets a key constant and an accessor:

~~~csharp
public static class CliffStrings
{
    public static class Notices
    {
        public const string MissingDependencyKey = "rider-test.strings.notices.missing-dependency";
        public static string MissingDependency(string culture) => Get(MissingDependencyKey, culture);
    }
}
~~~

Set `CatalogGenerationOptions.Nested` to get the same shape from the library
API. The flat `Key...` constants are independent of nesting; `sync` disables
them. If the set contains more than one clan, the clan becomes the first nested
class.

## JSON output

```json
{
  "sourceLanguage": "en-US",
  "cultures": {
    "en-US": { "rider-test.notices.missing.dependency": "..." },
    "zh-CN": { "rider-test.notices.missing.dependency": "..." }
  }
}
```

## Scope

This package is build-time and host-neutral. It does not reference Unity,
Godot, Unreal, BepInEx or a game API. A host adapter maps cultures and keys and
calls its own runtime API. `CliffFormat.I18n` provides the runtime reader;
generated catalogs stay optional and do not require it.
