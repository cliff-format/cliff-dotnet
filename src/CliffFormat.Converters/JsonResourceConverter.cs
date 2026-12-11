using System.Text.Encodings.Web;
using System.Text.Json;

namespace CliffFormat.Converters;

/// <summary>
///     Converts between CLIFF and a JSON object. With metadata, the document uses
///     an <c>entries</c> object; without it, the output is a flat key/value object.
/// </summary>
public sealed class JsonResourceConverter : IResourceConverter
{
    /// <inheritdoc />
    public string FormatName => "json";

    /// <inheritdoc />
    public string FileExtension => ".json";

    /// <inheritdoc />
    public ResourceReadResult Read(string text, ResourceReadOptions options)
    {
        Guard.NotNull(text, nameof(text));
        Guard.NotNull(options, nameof(options));

        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new CliffFormatException("A JSON resource document must be an object.");
            }

            JsonElement root = document.RootElement;
            ResourceReadOptions effective = ApplyMetadata(root, options);
            var entries = new List<ResourceEntry>();
            JsonElement values = root.TryGetProperty("entries", out JsonElement entriesElement)
                ? entriesElement
                : root;
            if (values.ValueKind != JsonValueKind.Object)
            {
                throw new CliffFormatException("The JSON entries value must be an object.");
            }

            foreach (JsonProperty property in values.EnumerateObject())
            {
                if (!root.TryGetProperty("entries", out _) && IsMetadataKey(property.Name))
                {
                    continue;
                }

                entries.Add(ReadEntry(property.Name, property.Value, effective));
            }

            return ResourceConverterHelpers.Create(effective, entries);
        }
        catch (JsonException exception)
        {
            throw new CliffFormatException($"Invalid JSON resource: {exception.Message}", exception);
        }
    }

    /// <inheritdoc />
    public string Write(CliffDocument document, ResourceWriteOptions? options = null)
    {
        Guard.NotNull(document, nameof(document));
        options ??= new ResourceWriteOptions();
        IReadOnlyList<ResourceEntry> entries = ResourceConverterHelpers.Entries(document, options);
        object payload;
        if (options.IncludeMetadata)
        {
            var map = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (ResourceEntry entry in entries)
            {
                map[entry.Key] = new Dictionary<string, object?>(StringComparer.Ordinal)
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
                ["entries"] = map
            };
        }
        else
        {
            payload = entries.ToDictionary(
                entry => entry.Key,
                entry => ResourceConverterHelpers.Value(entry, options),
                StringComparer.Ordinal);
        }

        return JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
    }

    private static ResourceReadOptions ApplyMetadata(
        JsonElement root,
        ResourceReadOptions options)
    {
        static string? String(JsonElement root, string name)
        {
            return root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }

        return options with
        {
            Namespace = String(root, "namespace") ?? options.Namespace,
            Clan = String(root, "clan") ?? options.Clan,
            SourceLanguage = String(root, "sourceLanguage") ?? options.SourceLanguage,
            TargetLanguage = String(root, "targetLanguage") ?? options.TargetLanguage
        };
    }

    private static ResourceEntry ReadEntry(
        string key,
        JsonElement value,
        ResourceReadOptions options)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            string text = value.GetString() ?? string.Empty;
            return options.ValueIsTarget
                ? new ResourceEntry(key, null, text)
                : new ResourceEntry(key, text, null);
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new CliffFormatException($"JSON entry '{key}' must be a string or an object.");
        }

        return new ResourceEntry(
            key,
            ReadString(value, "source"),
            ReadString(value, "target"),
            ReadString(value, "status"),
            ReadString(value, "type"),
            ReadString(value, "context"));
    }

    private static string? ReadString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static bool IsMetadataKey(string name)
    {
        return name is "namespace" or "clan" or "sourceLanguage" or "targetLanguage";
    }
}
