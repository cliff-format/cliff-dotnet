using System.Text.Encodings.Web;
using System.Text.Json;

namespace CliffFormat.Generators;

/// <summary>
///     Generates a JSON catalog with source and target text keyed by canonical ID.
/// </summary>
public static class JsonCatalogGenerator
{
    /// <summary>
    ///     Generates the catalog file for a translation set.
    /// </summary>
    /// <param name="set">
    ///     The translation set to generate.
    /// </param>
    /// <param name="options">
    ///     The file name and indentation settings.
    /// </param>
    /// <returns>
    ///     The generated JSON file.
    /// </returns>
    public static GeneratedFile Generate(
        CliffTranslationSet set,
        JsonCatalogOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(set);
        options ??= new JsonCatalogOptions();

        var sourceLanguages = set.Documents
            .Select(document => document.Header.SourceLanguage)
            .Where(language => !string.IsNullOrWhiteSpace(language))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (sourceLanguages.Count > 1)
        {
            throw new InvalidOperationException(
                $"A JSON catalog requires one source language, but the set contains {string.Join(", ", sourceLanguages)}.");
        }

        string sourceLanguage = sourceLanguages.FirstOrDefault() ?? "en-US";
        var cultures = new List<string> { sourceLanguage };
        foreach (string culture in set.Cultures)
        {
            if (!cultures.Contains(culture, StringComparer.OrdinalIgnoreCase))
            {
                cultures.Add(culture);
            }
        }

        var catalog = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (string culture in cultures)
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (CliffTranslationUnit unit in set.Units)
            {
                values[unit.CanonicalId] = unit.Targets.TryGetValue(culture, out string? target)
                    ? target
                    : unit.Source;
            }

            catalog[culture] = values;
        }

        var payload = new
        {
            sourceLanguage,
            cultures = catalog
        };
        string json = JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            WriteIndented = options.Indented,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });

        return new GeneratedFile(options.FileName, json.Replace("\r\n", "\n"));
    }
}
