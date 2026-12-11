using System.Collections;
using YamlDotNet.Serialization;

namespace CliffFormat.Converters;

/// <summary>Converts CLIFF and YAML resource maps.</summary>
public sealed class YamlResourceConverter : IResourceConverter
{
    /// <inheritdoc />
    public string FormatName => "yaml";

    /// <inheritdoc />
    public string FileExtension => ".yaml";

    /// <inheritdoc />
    public ResourceReadResult Read(string text, ResourceReadOptions options)
    {
        Guard.NotNull(text, nameof(text));
        Guard.NotNull(options, nameof(options));

        Dictionary<string, object?> root;
        try
        {
            root = new DeserializerBuilder().Build()
                .Deserialize<Dictionary<string, object?>>(text) ?? new Dictionary<string, object?>();
        }
        catch (Exception exception)
        {
            throw new CliffFormatException($"Invalid YAML resource: {exception.Message}", exception);
        }

        ResourceReadOptions effective = options with
        {
            Namespace = String(root, "namespace") ?? options.Namespace,
            Clan = String(root, "clan") ?? options.Clan,
            SourceLanguage = String(root, "sourceLanguage") ?? options.SourceLanguage,
            TargetLanguage = String(root, "targetLanguage") ?? options.TargetLanguage
        };

        IDictionary values = root.TryGetValue("entries", out object? entriesValue) && entriesValue is IDictionary
            ? (IDictionary)entriesValue
            : root;
        var entries = new List<ResourceEntry>();
        foreach (DictionaryEntry pair in values)
        {
            string key = pair.Key?.ToString() ?? string.Empty;
            if (key.Length == 0 || (values == root && IsMetadataKey(key)))
            {
                continue;
            }

            if (pair.Value is IDictionary map)
            {
                entries.Add(new ResourceEntry(
                    key,
                    MapString(map, "source"),
                    MapString(map, "target"),
                    MapString(map, "status"),
                    MapString(map, "type"),
                    MapString(map, "context")));
            }
            else
            {
                string value = pair.Value?.ToString() ?? string.Empty;
                entries.Add(effective.ValueIsTarget
                    ? new ResourceEntry(key, null, value)
                    : new ResourceEntry(key, value, null));
            }
        }

        return ResourceConverterHelpers.Create(effective, entries);
    }

    /// <inheritdoc />
    public string Write(CliffDocument document, ResourceWriteOptions? options = null)
    {
        Guard.NotNull(document, nameof(document));
        options ??= new ResourceWriteOptions();
        object payload;
        if (options.IncludeMetadata)
        {
            var entries = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (ResourceEntry entry in ResourceConverterHelpers.Entries(document, options))
            {
                entries[entry.Key] = new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["source"] = entry.Source,
                    ["target"] = entry.Target,
                    ["status"] = entry.Status,
                    ["type"] = entry.Type,
                    ["context"] = entry.Context
                };
            }

            payload = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["namespace"] = document.Header.Namespace,
                ["clan"] = document.Header.Clan,
                ["sourceLanguage"] = document.Header.SourceLanguage,
                ["targetLanguage"] = document.Header.TargetLanguage,
                ["entries"] = entries
            };
        }
        else
        {
            payload = ResourceConverterHelpers.Entries(document, options)
                .ToDictionary(entry => entry.Key,
                    entry => ResourceConverterHelpers.Value(entry, options),
                    StringComparer.Ordinal);
        }

        return new SerializerBuilder().Build().Serialize(payload);
    }

    private static string? String(Dictionary<string, object?> root, string key)
    {
        return root.TryGetValue(key, out object? value) ? value?.ToString() : null;
    }

    private static string? MapString(IDictionary map, string key)
    {
        return map.Contains(key) ? map[key]?.ToString() : null;
    }

    private static bool IsMetadataKey(string key)
    {
        return key is "namespace" or "clan" or "sourceLanguage" or "targetLanguage";
    }
}
