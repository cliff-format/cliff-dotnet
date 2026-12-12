using System.Text;

namespace CliffFormat.Generators;

/// <summary>
///     Generates a C# catalog with key constants and per-culture dictionaries.
/// </summary>
public static class CSharpCatalogGenerator
{
    /// <summary>
    ///     Generates the catalog file for a translation set.
    /// </summary>
    /// <param name="set">
    ///     The translation set to generate.
    /// </param>
    /// <param name="options">
    ///     The namespace, class name and constant settings.
    /// </param>
    /// <returns>
    ///     The generated C# file.
    /// </returns>
    public static GeneratedFile Generate(
        CliffTranslationSet set,
        CatalogGenerationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(set);
        options ??= new CatalogGenerationOptions();

        string sourceLanguage = GetSourceLanguage(set);
        List<string> cultures = GetCultures(set, sourceLanguage);
        var builder = new StringBuilder();
        builder.AppendLine($"public static class {options.ClassName}");
        builder.AppendLine("{");
        builder.AppendLine($"    public const string SourceLanguage = {Literal(sourceLanguage)};");
        builder.AppendLine();
        builder.AppendLine("    public static readonly IReadOnlyList<string> Cultures = new string[]");
        builder.AppendLine("    {");
        foreach (string culture in cultures)
        {
            builder.AppendLine($"        {Literal(culture)},");
        }

        builder.AppendLine("    };");
        builder.AppendLine();

        var reserved = new HashSet<string>(StringComparer.Ordinal)
        {
            "SourceLanguage",
            "Cultures",
            "All",
            "Get",
            "TryGet"
        };

        if (options.GenerateConstants)
        {
            var usedNames = new HashSet<string>(reserved, StringComparer.Ordinal);

            foreach (CliffTranslationUnit unit in set.Units)
            {
                string name = MakeIdentifier(unit.CanonicalId, usedNames);
                reserved.Add(name);
                builder.AppendLine($"    public const string {name} = {Literal(unit.CanonicalId)};");
            }

            builder.AppendLine();
        }

        if (options.Nested)
        {
            RenderNested(builder, set, reserved);
        }

        for (int index = 0; index < cultures.Count; index++)
        {
            string culture = cultures[index];
            builder.AppendLine(
                $"    private static readonly IReadOnlyDictionary<string, string> Culture{index} = new Dictionary<string, string>(StringComparer.Ordinal)");
            builder.AppendLine("    {");
            foreach (CliffTranslationUnit unit in set.Units)
            {
                string value = unit.Targets.TryGetValue(culture, out string? target)
                    ? target
                    : unit.Source;
                builder.AppendLine($"        [{Literal(unit.CanonicalId)}] = {Literal(value)},");
            }

            builder.AppendLine("    };");
            builder.AppendLine();
        }

        builder.AppendLine(
            "    public static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> All =");
        builder.AppendLine(
            "        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)");
        builder.AppendLine("        {");
        for (int index = 0; index < cultures.Count; index++)
        {
            builder.AppendLine($"            [{Literal(cultures[index])}] = Culture{index},");
        }

        builder.AppendLine("        };");
        builder.AppendLine();
        builder.AppendLine("    public static string Get(string key, string culture) =>");
        builder.AppendLine("        TryGet(key, culture, out var value) ? value : key;");
        builder.AppendLine();
        builder.AppendLine("    public static bool TryGet(string key, string culture, out string value)");
        builder.AppendLine("    {");
        builder.AppendLine(
            "        if (All.TryGetValue(culture, out var values) && values.TryGetValue(key, out var found))");
        builder.AppendLine("        {");
        builder.AppendLine("            value = found;");
        builder.AppendLine("            return true;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine(
            "        if (All.TryGetValue(SourceLanguage, out var source) && source.TryGetValue(key, out found))");
        builder.AppendLine("        {");
        builder.AppendLine("            value = found;");
        builder.AppendLine("            return true;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        value = key;");
        builder.AppendLine("        return false;");
        builder.AppendLine("    }");
        builder.AppendLine("}");

        var output = new StringBuilder();
        output.AppendLine("// <auto-generated/>");
        output.AppendLine("// Generated by CliffFormat.Generators.");
        output.AppendLine("using System;");
        output.AppendLine("using System.Collections.Generic;");
        output.AppendLine();

        if (!string.IsNullOrWhiteSpace(options.Namespace))
        {
            output.AppendLine($"namespace {options.Namespace}");
            output.AppendLine("{");
            foreach (string line in builder.ToString().Replace("\r\n", "\n").Split('\n'))
            {
                if (line.Length == 0)
                {
                    output.AppendLine();
                }
                else
                {
                    output.Append("    ");
                    output.AppendLine(line);
                }
            }

            output.AppendLine("}");
        }
        else
        {
            output.Append(builder);
        }

        return new GeneratedFile(
            options.FileName,
            output.ToString().Replace("\r\n", "\n"));
    }

    private static void RenderNested(
        StringBuilder builder,
        CliffTranslationSet set,
        HashSet<string> reserved)
    {
        bool includeClan = set.Units
            .Select(unit => unit.Clan)
            .Distinct(StringComparer.Ordinal)
            .Count() > 1;

        var root = new NestedNode();
        foreach (CliffTranslationUnit unit in set.Units)
        {
            var segments = new List<string>();
            if (includeClan)
            {
                segments.Add(unit.Clan);
            }

            (string group, string id) = SplitCanonicalId(unit.CanonicalId);
            segments.AddRange(group.Split('.', StringSplitOptions.RemoveEmptyEntries));
            NestedNode node = root.GetOrAdd(segments);
            node.Units.Add(unit);
            node.EntryIds[unit.CanonicalId] = id;
        }

        var rootReserved = new HashSet<string>(reserved, StringComparer.Ordinal);
        RenderNestedNode(builder, root, 1, rootReserved);
    }

    private static void RenderNestedNode(
        StringBuilder builder,
        NestedNode node,
        int indent,
        HashSet<string> reserved)
    {
        string padding = new(' ', indent * 4);
        var used = new HashSet<string>(reserved, StringComparer.Ordinal);
        var childNames = new Dictionary<NestedNode, string>();
        foreach (KeyValuePair<string, NestedNode> child in node.Children.OrderBy(pair => pair.Key,
                     StringComparer.Ordinal))
        {
            childNames[child.Value] = Unique(used, Identifier(child.Key));
        }

        foreach (CliffTranslationUnit unit in node.Units.OrderBy(unit => unit.CanonicalId, StringComparer.Ordinal))
        {
            string name = Unique(used, Identifier(node.EntryIds[unit.CanonicalId]));
            string keyName = Unique(used, name + "Key");
            builder.Append(padding).Append("public const string ").Append(keyName)
                .Append(" = ").Append(Literal(unit.CanonicalId)).AppendLine(";");
            builder.Append(padding).Append("public static string ").Append(name)
                .Append("(string culture) => Get(").Append(keyName).AppendLine(", culture);");
            builder.AppendLine();
        }

        foreach (KeyValuePair<string, NestedNode> child in node.Children.OrderBy(pair => pair.Key,
                     StringComparer.Ordinal))
        {
            builder.Append(padding).Append("public static class ").Append(childNames[child.Value]).AppendLine();
            builder.Append(padding).AppendLine("{");
            RenderNestedNode(builder, child.Value, indent + 1, new HashSet<string>(StringComparer.Ordinal));
            builder.Append(padding).AppendLine("}");
            builder.AppendLine();
        }
    }

    private static (string Group, string Id) SplitCanonicalId(string canonicalId)
    {
        string[] parts = canonicalId.Split('.');
        if (parts.Length < 3)
        {
            return (string.Empty, canonicalId);
        }

        string id = parts[parts.Length - 1];
        string group = parts.Length > 3
            ? string.Join(".", parts, 2, parts.Length - 3)
            : string.Empty;
        return (group, id);
    }

    private static string Identifier(string value)
    {
        string name = ToPascalCase(value);
        if (name.Length == 0)
        {
            return "Entry";
        }

        if (char.IsDigit(name[0]))
        {
            name = "_" + name;
        }

        return name;
    }

    private static string ToPascalCase(string value)
    {
        var builder = new StringBuilder(value.Length);
        bool capitalize = true;
        foreach (char character in value)
        {
            if (character is '-' or '_' or '.' or ' ')
            {
                capitalize = true;
                continue;
            }

            builder.Append(capitalize ? char.ToUpperInvariant(character) : character);
            capitalize = false;
        }

        return builder.ToString();
    }

    private static string Unique(HashSet<string> used, string name)
    {
        if (used.Add(name))
        {
            return name;
        }

        for (int suffix = 2; ; suffix++)
        {
            string candidate = name + "_" + suffix;
            if (used.Add(candidate))
            {
                return candidate;
            }
        }
    }

    private static string GetSourceLanguage(CliffTranslationSet set)
    {
        var languages = set.Documents
            .Select(document => document.Header.SourceLanguage)
            .Where(language => !string.IsNullOrWhiteSpace(language))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return languages.Count switch
        {
            0 => "en-US",
            1 => languages[0],
            _ => throw new InvalidOperationException(
                $"A C# catalog requires one source language, but the set contains {string.Join(", ", languages)}.")
        };
    }

    private static List<string> GetCultures(CliffTranslationSet set, string sourceLanguage)
    {
        var cultures = new List<string> { sourceLanguage };
        foreach (string culture in set.Cultures)
        {
            if (!cultures.Contains(culture, StringComparer.OrdinalIgnoreCase))
            {
                cultures.Add(culture);
            }
        }

        return cultures;
    }

    private static string MakeIdentifier(string canonical, HashSet<string> used)
    {
        string[] parts = canonical.Split(['.', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
        var builder = new StringBuilder("Key");
        foreach (string part in parts)
        {
            if (part.Length == 0)
            {
                continue;
            }

            builder.Append(char.ToUpperInvariant(part[0]));
            builder.Append(part.AsSpan(1));
        }

        string candidate = builder.ToString();
        int suffix = 2;
        while (!used.Add(candidate))
        {
            candidate = $"{builder}_{suffix++}";
        }

        return candidate;
    }

    private static string Literal(string value)
    {
        var builder = new StringBuilder(value.Length + 2);
        builder.Append('"');
        foreach (char character in value)
        {
            switch (character)
            {
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    if (char.IsControl(character))
                    {
                        builder.Append($"\\u{(int)character:X4}");
                    }
                    else
                    {
                        builder.Append(character);
                    }

                    break;
            }
        }

        builder.Append('"');
        return builder.ToString();
    }

    private sealed class NestedNode
    {
        public Dictionary<string, NestedNode> Children { get; } = new(StringComparer.Ordinal);

        public List<CliffTranslationUnit> Units { get; } = [];

        public Dictionary<string, string> EntryIds { get; } = new(StringComparer.Ordinal);

        public NestedNode GetOrAdd(IReadOnlyList<string> segments)
        {
            NestedNode node = this;
            foreach (string segment in segments)
            {
                if (!node.Children.TryGetValue(segment, out NestedNode? child))
                {
                    child = new NestedNode();
                    node.Children.Add(segment, child);
                }

                node = child;
            }

            return node;
        }
    }
}
