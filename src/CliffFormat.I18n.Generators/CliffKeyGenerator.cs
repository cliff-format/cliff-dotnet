using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace CliffFormat.I18n.Generators;

/// <summary>
///     Generates typed key constants or RESX-backed accessors from CLIFF
///     additional files.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class CliffKeyGenerator : IIncrementalGenerator
{
    private const string GeneratorName = "CliffFormat.I18n.Generators";
    private const string GeneratorVersion = "1.2.0";

    /// <summary>
    ///     Registers the incremental generator pipeline.
    /// </summary>
    /// <param name="context">The incremental generator context.</param>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<CatalogFile> files = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".cliff", StringComparison.OrdinalIgnoreCase))
            .Select(static (file, cancellationToken) => new CatalogFile(
                file.Path,
                file.GetText(cancellationToken)?.ToString() ?? string.Empty));

        IncrementalValueProvider<GeneratorOptions> options = context.AnalyzerConfigOptionsProvider
            .Select(static (provider, _) => new GeneratorOptions(
                GetOption(provider, "build_property.CliffI18nNamespace") ?? "CliffFormat.Generated",
                GetOption(provider, "build_property.CliffI18nClassName") ?? "CliffKeys",
                !string.Equals(GetOption(provider, "build_property.CliffI18nNestedClass"), "false",
                    StringComparison.OrdinalIgnoreCase),
                NormalizeStyle(GetOption(provider, "build_property.CliffI18nAccessorStyle")),
                GetOption(provider, "build_property.CliffI18nResourceBaseName") ?? string.Empty,
                !string.Equals(GetOption(provider, "build_property.CliffI18nCultureProperty"), "false",
                    StringComparison.OrdinalIgnoreCase),
                string.Equals(GetOption(provider, "build_property.CliffI18nResourceKeyConstants"), "true",
                    StringComparison.OrdinalIgnoreCase),
                NormalizeAccessibility(GetOption(provider, "build_property.CliffI18nAccessibility"))));

        context.RegisterSourceOutput(
            files.Collect().Combine(options),
            static (production, input) =>
            {
                (ImmutableArray<CatalogFile> catalogFiles, GeneratorOptions settings) = input;
                Execute(production, catalogFiles, settings);
            });
    }

    private static void Execute(
        SourceProductionContext context,
        ImmutableArray<CatalogFile> files,
        GeneratorOptions options)
    {
        var keys = new List<CliffKeyInfo>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (CatalogFile file in files)
        {
            var problems = new List<string>();
            IReadOnlyList<CliffKeyInfo> parsed = CliffCatalogReader.Read(file.Text, problems);
            foreach (string problem in problems)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    GeneratorDiagnostics.InvalidCatalog,
                    Location.None,
                    file.Path,
                    problem));
            }

            foreach (CliffKeyInfo key in parsed)
            {
                if (seen.Add(key.Canonical))
                {
                    keys.Add(key);
                }
            }
        }

        if (keys.Count == 0)
        {
            return;
        }

        keys.Sort(static (left, right) => string.CompareOrdinal(left.Canonical, right.Canonical));
        if (options.IsResourceAccessor)
        {
            if (string.IsNullOrWhiteSpace(options.ResourceBaseName))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    GeneratorDiagnostics.MissingResourceBaseName,
                    Location.None));
                return;
            }

            var resourceBaseNames = keys
                .Select(key => new { key.Namespace, key.Clan })
                .Distinct()
                .Select(key => options.ResourceBaseName
                    .Replace("{namespace}", key.Namespace)
                    .Replace("{clan}", key.Clan))
                .ToList();
            if (resourceBaseNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() != resourceBaseNames.Count)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    GeneratorDiagnostics.AmbiguousResourceBaseName,
                    Location.None));
                return;
            }

            string resourceSource = RenderResources(keys, options);
            context.AddSource(options.ClassName + ".g.cs", SourceText.From(resourceSource, Encoding.UTF8));
            return;
        }

        string source = RenderKeys(keys, options);
        context.AddSource("CliffKeys.g.cs", SourceText.From(source, Encoding.UTF8));
    }

    private static string RenderKeys(IReadOnlyList<CliffKeyInfo> keys, GeneratorOptions options)
    {
        var builder = new StringBuilder();
        builder.AppendLine("// <auto-generated/>");
        builder.AppendLine("#nullable enable");
        builder.AppendLine();
        builder.Append("namespace ").Append(options.Namespace).AppendLine();
        builder.AppendLine("{");
        builder.Append("    [global::System.CodeDom.Compiler.GeneratedCode(\"").Append(GeneratorName).Append("\", \"")
            .Append(GeneratorVersion).AppendLine("\")]");
        builder.Append("    ").Append(options.Accessibility).Append(" static class ").Append(options.ClassName)
            .AppendLine();
        builder.AppendLine("    {");

        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (CliffKeyInfo key in keys)
        {
            string name = Unique(used,
                CliffIdentifierNames.ToPascal(key.Namespace) + CliffIdentifierNames.ToPascal(key.Clan) +
                CliffIdentifierNames.ToPascal(key.Group) + CliffIdentifierNames.ToPascal(key.Id));
            builder.Append("        public const string ").Append(name).Append(" = ").Append(Quote(key.Canonical))
                .AppendLine(";");
        }

        if (options.Nested)
        {
            var root = new CatalogNode(string.Empty);
            foreach (CliffKeyInfo key in keys)
            {
                root.Add(key);
            }

            RenderKeyNode(builder, root, 2);
        }

        builder.AppendLine("    }");
        builder.AppendLine("}");
        return builder.ToString();
    }

    private static void RenderKeyNode(StringBuilder builder, CatalogNode node, int indent)
    {
        string padding = new(' ', indent * 4);
        foreach (CatalogNode child in node.Children.OrderBy(static child => child.Key, StringComparer.Ordinal)
                     .Select(static child => child.Value))
        {
            string className = CliffIdentifierNames.ToPascal(child.Name);
            builder.Append(padding).Append("public static class ").Append(className).AppendLine();
            builder.Append(padding).AppendLine("{");
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> entry in child.Entries.OrderBy(static entry => entry.Key,
                         StringComparer.Ordinal))
            {
                string name = Unique(used, CliffIdentifierNames.ToPascal(entry.Key));
                if (string.Equals(name, className, StringComparison.Ordinal))
                {
                    name = Unique(used, name + "Key");
                }

                builder.Append(padding).Append("    public const string ").Append(name).Append(" = ")
                    .Append(Quote(entry.Value)).AppendLine(";");
            }

            RenderKeyNode(builder, child, indent + 1);
            builder.Append(padding).AppendLine("}");
        }
    }

    private static string RenderResources(IReadOnlyList<CliffKeyInfo> keys, GeneratorOptions options)
    {
        var builder = new StringBuilder();
        builder.AppendLine("// <auto-generated/>");
        builder.AppendLine("#nullable enable");
        builder.AppendLine();
        builder.Append("namespace ").Append(options.Namespace).AppendLine();
        builder.AppendLine("{");
        builder.Append("    [global::System.CodeDom.Compiler.GeneratedCode(\"").Append(GeneratorName).Append("\", \"")
            .Append(GeneratorVersion).AppendLine("\")]");
        builder.Append("    ").Append(options.Accessibility).Append(" static class ").Append(options.ClassName)
            .AppendLine();
        builder.AppendLine("    {");

        if (options.CultureProperty)
        {
            builder.AppendLine(
                "        /// <summary>Culture used by the generated accessors; null uses the current UI culture.</summary>");
            builder.AppendLine("        public static global::System.Globalization.CultureInfo? Culture { get; set; }");
            builder.AppendLine();
        }

        string rootReference = (string.IsNullOrWhiteSpace(options.Namespace)
                                   ? string.Empty
                                   : "global::" + options.Namespace + ".")
                               + options.ClassName;
        var root = new ResourceRoot();
        foreach (CliffKeyInfo key in keys)
        {
            root.Add(key);
        }

        var usedClanNames = new HashSet<string>(StringComparer.Ordinal) { "Culture" };
        foreach (ResourceClan clan in root.Clans
                     .OrderBy(static pair => pair.Value.Clan, StringComparer.Ordinal)
                     .ThenBy(static pair => pair.Value.Namespace, StringComparer.Ordinal)
                     .Select(static pair => pair.Value))
        {
            string clanName = Unique(usedClanNames, CliffIdentifierNames.ToPascal(clan.Clan));
            RenderResourceClan(builder, clan, clanName, rootReference, options, 2);
        }

        builder.AppendLine("    }");
        builder.AppendLine("}");
        return builder.ToString();
    }

    private static void RenderResourceClan(
        StringBuilder builder,
        ResourceClan clan,
        string clanName,
        string rootReference,
        GeneratorOptions options,
        int indent)
    {
        string padding = new(' ', indent * 4);
        string memberPadding = padding + "    ";
        string resourceBaseName = options.ResourceBaseName
            .Replace("{namespace}", clan.Namespace)
            .Replace("{clan}", clan.Clan);
        string cultureArgument = options.CultureProperty ? rootReference + ".Culture" : "null";

        builder.Append(padding).Append(options.Accessibility).Append(" static class ").Append(clanName).AppendLine();
        builder.Append(padding).AppendLine("{");
        builder.Append(memberPadding)
            .AppendLine("private static readonly global::System.Resources.ResourceManager __ResourceManager =");
        builder.Append(memberPadding).Append("    new global::System.Resources.ResourceManager(")
            .Append(Quote(resourceBaseName))
            .Append(", typeof(").Append(rootReference).AppendLine(").Assembly);");
        builder.AppendLine();
        builder.Append(memberPadding).AppendLine("public static string GetString(string key) => __GetString(key);");
        builder.AppendLine();
        builder.Append(memberPadding).AppendLine("private static string __GetString(string key)");
        builder.Append(memberPadding).AppendLine("{");
        builder.Append(memberPadding).AppendLine("    try");
        builder.Append(memberPadding).AppendLine("    {");
        builder.Append(memberPadding).Append("        return __ResourceManager.GetString(key, ").Append(cultureArgument)
            .AppendLine(") ?? key;");
        builder.Append(memberPadding).AppendLine("    }");
        builder.Append(memberPadding)
            .AppendLine("    catch (global::System.Resources.MissingManifestResourceException)");
        builder.Append(memberPadding).AppendLine("    {");
        builder.Append(memberPadding).AppendLine("        return key;");
        builder.Append(memberPadding).AppendLine("    }");
        builder.Append(memberPadding).AppendLine("    catch (global::System.InvalidOperationException)");
        builder.Append(memberPadding).AppendLine("    {");
        builder.Append(memberPadding).AppendLine("        return key;");
        builder.Append(memberPadding).AppendLine("    }");
        builder.Append(memberPadding).AppendLine("}");
        builder.AppendLine();

        var reserved = new HashSet<string>(StringComparer.Ordinal)
        {
            "GetString",
            "__GetString",
            "__ResourceManager",
            "Equals",
            "GetHashCode",
            "GetType",
            "MemberwiseClone",
            "ReferenceEquals",
            "ToString"
        };
        RenderResourceGroup(builder, clan, options, indent + 1, reserved);
        builder.Append(padding).AppendLine("}");
        builder.AppendLine();
    }

    private static void RenderResourceGroup(
        StringBuilder builder,
        ResourceGroup group,
        GeneratorOptions options,
        int indent,
        HashSet<string> reserved)
    {
        string padding = new(' ', indent * 4);
        var used = new HashSet<string>(reserved, StringComparer.Ordinal);
        var childNames = new Dictionary<ResourceGroup, string>();
        foreach (ResourceGroup child in group.Children
                     .OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                     .Select(static pair => pair.Value))
        {
            childNames[child] = Unique(used, CliffIdentifierNames.ToPascal(child.Name));
        }

        foreach (ResourceEntry entry in group.Entries.OrderBy(static entry => entry.Canonical, StringComparer.Ordinal))
        {
            string name = Unique(used, CliffIdentifierNames.ToPascal(entry.Id));
            if (options.ResourceKeyConstants)
            {
                string keyName = Unique(used, name + "Key");
                builder.Append(padding).Append("public const string ").Append(keyName).Append(" = ")
                    .Append(Quote(entry.Canonical)).AppendLine(";");
                builder.Append(padding).Append("public static string ").Append(name).Append(" => __GetString(")
                    .Append(keyName).AppendLine(");");
            }
            else
            {
                builder.Append(padding).Append("public static string ").Append(name).Append(" => __GetString(")
                    .Append(Quote(entry.Canonical)).AppendLine(");");
            }

            builder.AppendLine();
        }

        foreach (ResourceGroup child in group.Children
                     .OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                     .Select(static pair => pair.Value))
        {
            builder.Append(padding).Append("public static class ").Append(childNames[child]).AppendLine();
            builder.Append(padding).AppendLine("{");
            RenderResourceGroup(builder, child, options, indent + 1, new HashSet<string>(StringComparer.Ordinal));
            builder.Append(padding).AppendLine("}");
            builder.AppendLine();
        }
    }

    private static string NormalizeStyle(string? value)
    {
        return string.Equals(value, "resources", StringComparison.OrdinalIgnoreCase) ? "resources" : "keys";
    }

    private static string NormalizeAccessibility(string? value)
    {
        return string.Equals(value, "internal", StringComparison.OrdinalIgnoreCase) ? "internal" : "public";
    }

    private static string Unique(HashSet<string> used, string name)
    {
        if (used.Add(name))
        {
            return name;
        }

        for (int index = 2; ; index++)
        {
            string candidate = name + "_" + index;
            if (used.Add(candidate))
            {
                return candidate;
            }
        }
    }

    private static string Quote(string value)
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
                        builder.Append("\\u").Append(((int)character).ToString("X4"));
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

    private static string? GetOption(AnalyzerConfigOptionsProvider provider, string name)
    {
        return provider.GlobalOptions.TryGetValue(name, out string? value) && !string.IsNullOrEmpty(value)
            ? value
            : null;
    }

    private sealed class GeneratorOptions
    {
        public GeneratorOptions(
            string @namespace,
            string className,
            bool nested,
            string accessorStyle,
            string resourceBaseName,
            bool cultureProperty,
            bool resourceKeyConstants,
            string accessibility)
        {
            Namespace = @namespace;
            ClassName = className;
            Nested = nested;
            AccessorStyle = accessorStyle;
            ResourceBaseName = resourceBaseName;
            CultureProperty = cultureProperty;
            ResourceKeyConstants = resourceKeyConstants;
            Accessibility = accessibility;
        }

        public string Namespace { get; }

        public string ClassName { get; }

        public bool Nested { get; }

        public string AccessorStyle { get; }

        public string ResourceBaseName { get; }

        public bool CultureProperty { get; }

        public bool ResourceKeyConstants { get; }

        public string Accessibility { get; }

        public bool IsResourceAccessor => string.Equals(AccessorStyle, "resources", StringComparison.Ordinal);
    }

    private sealed class CatalogNode
    {
        public CatalogNode(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public Dictionary<string, CatalogNode> Children { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, string> Entries { get; } = new(StringComparer.Ordinal);

        public void Add(CliffKeyInfo key)
        {
            CatalogNode node = this;
            if (key.Clan.Length > 0)
            {
                node = GetOrAdd(node, key.Clan);
            }

            if (key.Group.Length > 0)
            {
                foreach (string segment in key.Group.Split('.'))
                {
                    node = GetOrAdd(node, segment);
                }
            }

            node.Entries[key.Id] = key.Canonical;
        }

        private static CatalogNode GetOrAdd(CatalogNode node, string name)
        {
            if (!node.Children.TryGetValue(name, out CatalogNode? child))
            {
                child = new CatalogNode(name);
                node.Children.Add(name, child);
            }

            return child;
        }
    }

    private sealed class ResourceRoot
    {
        public Dictionary<string, ResourceClan> Clans { get; } = new(StringComparer.Ordinal);

        public void Add(CliffKeyInfo key)
        {
            string clanKey = key.Namespace + "\u001F" + key.Clan;
            if (!Clans.TryGetValue(clanKey, out ResourceClan? clan))
            {
                clan = new ResourceClan(key.Namespace, key.Clan);
                Clans.Add(clanKey, clan);
            }

            ResourceGroup group = clan;
            if (key.Group.Length > 0)
            {
                foreach (string segment in key.Group.Split('.'))
                {
                    group = group.GetOrAdd(segment);
                }
            }

            group.Entries.Add(new ResourceEntry(key.Id, key.Canonical));
        }
    }

    private sealed class ResourceClan : ResourceGroup
    {
        public ResourceClan(string @namespace, string clan)
            : base(clan)
        {
            Namespace = @namespace;
            Clan = clan;
        }

        public string Namespace { get; }

        public string Clan { get; }
    }

    private class ResourceGroup
    {
        public ResourceGroup(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public Dictionary<string, ResourceGroup> Children { get; } = new(StringComparer.Ordinal);

        public List<ResourceEntry> Entries { get; } = [];

        public ResourceGroup GetOrAdd(string name)
        {
            if (!Children.TryGetValue(name, out ResourceGroup? child))
            {
                child = new ResourceGroup(name);
                Children.Add(name, child);
            }

            return child;
        }
    }

    private sealed class ResourceEntry
    {
        public ResourceEntry(string id, string canonical)
        {
            Id = id;
            Canonical = canonical;
        }

        public string Id { get; }

        public string Canonical { get; }
    }

    private sealed class CatalogFile
    {
        public CatalogFile(string path, string text)
        {
            Path = path;
            Text = text;
        }

        public string Path { get; }

        public string Text { get; }
    }
}
