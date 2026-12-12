using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CliffFormat.Authoring;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CliffFormat.Cli;

/// <summary>
///     Reads <c>[CliffCatalog]</c> declarations from C# syntax without loading
///     the project or its references.
/// </summary>
internal static class AuthoringScanner
{
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    private static readonly Regex SummaryPattern = new(
        "<summary>(.*?)</summary>",
        RegexOptions.Singleline | RegexOptions.CultureInvariant);

    private static readonly Regex DocumentationPrefix = new(
        "^\\s*///\\s?",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    private static readonly Regex Whitespace = new(
        "\\s+",
        RegexOptions.CultureInvariant);

    internal static ScanResult Scan(IEnumerable<string> files)
    {
        var result = new ScanResult();
        foreach (string file in files)
        {
            string text;
            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                result.Diagnostics.Add(new ScanDiagnostic(file, 1, exception.Message));
                continue;
            }

            SyntaxTree tree = CSharpSyntaxTree.ParseText(
                SourceText.From(text, Encoding.UTF8),
                ParseOptions,
                file);
            foreach (Diagnostic diagnostic in tree.GetDiagnostics()
                         .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
            {
                result.Diagnostics.Add(new ScanDiagnostic(
                    file,
                    diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1,
                    diagnostic.GetMessage()));
            }

            CompilationUnitSyntax root = tree.GetCompilationUnitRoot();
            foreach (ClassDeclarationSyntax declaration in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (FindAttribute(declaration, "CliffCatalog") is not null)
                {
                    ReadCatalog(declaration, file, result);
                }
            }
        }

        foreach (CatalogDeclaration catalog in result.Catalogs.Where(catalog =>
                     catalog.Groups.All(group => group.Messages.Count == 0)))
        {
            result.Diagnostics.Add(new ScanDiagnostic(
                catalog.File ?? "(unknown)",
                catalog.Line ?? 1,
                $"CLIFF catalog '{catalog.Namespace}.{catalog.Clan}' declares no messages."));
        }

        foreach (CatalogDeclaration catalog in result.Catalogs)
        {
            foreach (IGrouping<string, MessageDeclaration> duplicate in catalog.Groups
                         .SelectMany(group => group.Messages)
                         .GroupBy(message => message.Id, StringComparer.Ordinal)
                         .Where(group => group.Count() > 1))
            {
                foreach (MessageDeclaration message in duplicate.Skip(1))
                {
                    result.Diagnostics.Add(new ScanDiagnostic(
                        message.File,
                        message.Line,
                        $"Entry '{duplicate.Key}' is declared more than once in catalog " +
                        $"'{catalog.Namespace}.{catalog.Clan}'."));
                }
            }
        }

        return result;
    }

    private static void ReadCatalog(ClassDeclarationSyntax declaration, string file, ScanResult result)
    {
        AttributeSyntax? attribute = FindAttribute(declaration, "CliffCatalog");
        if (attribute is null)
        {
            return;
        }

        string? @namespace = PositionalString(attribute, 0);
        string? clan = PositionalString(attribute, 1);
        if (@namespace is null || clan is null)
        {
            AddError(result, file, attribute, "A CLIFF catalog requires literal namespace and clan arguments.");
            return;
        }

        if (!CliffIdentifier.IsValidName(@namespace) || !CliffIdentifier.IsValidName(clan))
        {
            AddError(result, file, attribute, $"'{@namespace}.{clan}' is not a valid CLIFF namespace and clan.");
            return;
        }

        string sourceLanguage = ReadString(attribute, "SourceLanguage", result, file, attribute) ?? "en-US";
        string defaultType = ReadString(attribute, "DefaultType", result, file, attribute) ?? "sentence";
        CatalogDeclaration catalog = result.GetOrAddCatalog(@namespace, clan);
        catalog.File ??= file;
        catalog.Line ??= attribute.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
        if (catalog.SourceLanguage is null)
        {
            catalog.SourceLanguage = sourceLanguage;
        }
        else if (!string.Equals(catalog.SourceLanguage, sourceLanguage, StringComparison.OrdinalIgnoreCase))
        {
            AddError(
                result,
                file,
                attribute,
                $"Source language '{sourceLanguage}' differs from '{catalog.SourceLanguage}' for the same catalog.");
            return;
        }

        catalog.DefaultType ??= defaultType;
        catalog.Title ??= ReadString(attribute, "Title", result, file, attribute);
        catalog.Info ??= ReadString(attribute, "Info", result, file, attribute);
        catalog.Standard ??= ReadString(attribute, "Standard", result, file, attribute);
        IReadOnlyList<string>? dependencies = ReadStringArray(attribute, "Dependencies", result, file, attribute);
        if (dependencies is not null)
        {
            foreach (string dependency in dependencies)
            {
                if (!catalog.Dependencies.Contains(dependency))
                {
                    catalog.Dependencies.Add(dependency);
                }
            }
        }

        ReadMembers(declaration, file, catalog, null, result);
    }

    private static void ReadMembers(
        ClassDeclarationSyntax declaration,
        string file,
        CatalogDeclaration catalog,
        string? parentPath,
        ScanResult result)
    {
        bool isCatalog = parentPath is null;
        foreach (FieldDeclarationSyntax field in declaration.Members.OfType<FieldDeclarationSyntax>())
        {
            if (FindAttribute(field, "CliffMessage") is not null && isCatalog)
            {
                AddError(
                    result,
                    file,
                    field,
                    "CLIFF messages must be declared in a nested group class, not directly on the catalog.");
            }
        }

        foreach (ClassDeclarationSyntax nested in declaration.Members.OfType<ClassDeclarationSyntax>())
        {
            if (FindAttribute(nested, "CliffCatalog") is not null)
            {
                continue;
            }

            string groupPath = GroupPath(nested, parentPath, result, file);
            if (groupPath.Length == 0)
            {
                continue;
            }

            GroupDeclaration group = catalog.GetOrAddGroup(groupPath);
            ApplyGroupMetadata(group, nested, catalog, parentPath, result, file);
            ReadMessages(nested, file, group, result);
            ReadMembers(nested, file, catalog, groupPath, result);
        }
    }

    private static string GroupPath(
        ClassDeclarationSyntax declaration,
        string? parentPath,
        ScanResult result,
        string file)
    {
        AttributeSyntax? attribute = FindAttribute(declaration, "CliffGroup");
        string? explicitPath = ReadString(attribute, "Path", result, file, (SyntaxNode?)attribute ?? declaration);
        string path = explicitPath ?? CliffNaming.ToKebabCase(declaration.Identifier.ValueText);
        if (parentPath is not null && explicitPath is null)
        {
            path = parentPath + "." + path;
        }

        foreach (string segment in path.Split('.'))
        {
            if (!CliffIdentifier.IsValidName(segment))
            {
                AddError(
                    result,
                    file,
                    (SyntaxNode?)attribute ?? declaration,
                    $"'{path}' is not a valid CLIFF group path.");
                return string.Empty;
            }
        }

        return path;
    }

    private static void ApplyGroupMetadata(
        GroupDeclaration group,
        ClassDeclarationSyntax declaration,
        CatalogDeclaration catalog,
        string? parentPath,
        ScanResult result,
        string file)
    {
        AttributeSyntax? attribute = FindAttribute(declaration, "CliffGroup");
        SyntaxNode location = (SyntaxNode?)attribute ?? declaration;
        string? type = ReadString(attribute, "Type", result, file, location);
        string? context = ReadString(attribute, "Context", result, file, location);
        int? maxWidth = ReadInt(attribute, "MaxWidth", result, file, location);
        IReadOnlyList<string>? emotions = ReadStringArray(attribute, "Emotions", result, file, location);

        if (type is not null)
        {
            group.Type = type;
        }

        group.Context = context ?? Summary(declaration) ?? group.Context;
        if (maxWidth is not null)
        {
            if (maxWidth <= 0)
            {
                AddError(result, file, attribute!, "max-width must be a positive integer.");
            }
            else
            {
                group.MaxWidth = maxWidth;
            }
        }

        if (emotions is not null && group.Emotions.Count == 0)
        {
            group.Emotions.AddRange(emotions);
        }

        if (parentPath is null ||
            catalog.Groups.FirstOrDefault(item => string.Equals(item.Path, parentPath, StringComparison.Ordinal)) is not
            { } parent)
        {
            return;
        }

        group.Type ??= parent.Type;
        group.Context ??= parent.Context;
        group.MaxWidth ??= parent.MaxWidth;
        if (group.Emotions.Count == 0)
        {
            group.Emotions.AddRange(parent.Emotions);
        }
    }

    private static void ReadMessages(
        ClassDeclarationSyntax declaration,
        string file,
        GroupDeclaration group,
        ScanResult result)
    {
        foreach (FieldDeclarationSyntax field in declaration.Members.OfType<FieldDeclarationSyntax>())
        {
            AttributeSyntax? attribute = FindAttribute(field, "CliffMessage");
            if (attribute is null)
            {
                continue;
            }

            if (!field.Modifiers.Any(SyntaxKind.ConstKeyword) || !IsStringType(field.Declaration.Type))
            {
                AddError(
                    result,
                    file,
                    attribute,
                    "A CLIFF message must be a 'const string' field.");
                continue;
            }

            foreach (VariableDeclaratorSyntax variable in field.Declaration.Variables)
            {
                string? source = StringValue(variable.Initializer?.Value);
                if (source is null)
                {
                    AddError(
                        result,
                        file,
                        variable,
                        $"CLIFF message '{variable.Identifier.ValueText}' requires a string literal initializer.");
                    continue;
                }

                if (source.Length == 0)
                {
                    AddError(
                        result,
                        file,
                        variable,
                        $"CLIFF message '{variable.Identifier.ValueText}' must not be empty.");
                    continue;
                }

                string id = ReadString(attribute, "Id", result, file, variable) ??
                            CliffNaming.ToKebabCase(variable.Identifier.ValueText);
                if (!CliffIdentifier.IsValidName(id))
                {
                    AddError(
                        result,
                        file,
                        variable,
                        $"'{id}' is not a valid CLIFF entry ID. Set CliffMessage.Id explicitly.");
                    continue;
                }

                if (group.Messages.Any(message => string.Equals(message.Id, id, StringComparison.Ordinal)))
                {
                    AddError(
                        result,
                        file,
                        variable,
                        $"Entry '{id}' is declared more than once in group '{group.Path}'.");
                    continue;
                }

                int? maxWidth = ReadInt(attribute, "MaxWidth", result, file, attribute);
                if (maxWidth is not null && maxWidth <= 0)
                {
                    AddError(result, file, attribute, "max-width must be a positive integer.");
                    maxWidth = null;
                }

                group.Messages.Add(new MessageDeclaration
                {
                    Id = id,
                    Source = source,
                    Type = ReadString(attribute, "Type", result, file, attribute),
                    Context = ReadString(attribute, "Context", result, file, attribute) ?? Summary(field),
                    MaxWidth = maxWidth,
                    Emotions = ReadStringArray(attribute, "Emotions", result, file, attribute)?.ToList() ?? [],
                    Reference = RelativePath(file),
                    File = file,
                    Line = variable.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1
                });
            }
        }
    }

    private static string RelativePath(string file)
    {
        string relative = Path.GetRelativePath(Directory.GetCurrentDirectory(), Path.GetFullPath(file));
        return relative.Replace('\\', '/');
    }

    private static string? Summary(SyntaxNode node)
    {
        string text = node.GetLeadingTrivia().ToFullString();
        Match match = SummaryPattern.Match(text);
        if (!match.Success)
        {
            return null;
        }

        string inner = DocumentationPrefix.Replace(match.Groups[1].Value, string.Empty);
        inner = Whitespace.Replace(inner, " ").Trim();
        inner = WebUtility.HtmlDecode(inner);
        return inner.Length == 0 ? null : inner;
    }

    private static bool IsStringType(TypeSyntax type)
    {
        return type switch
        {
            PredefinedTypeSyntax predefined => predefined.Keyword.IsKind(SyntaxKind.StringKeyword),
            QualifiedNameSyntax qualified => string.Equals(
                qualified.ToString(),
                "System.String",
                StringComparison.Ordinal),
            IdentifierNameSyntax identifier => string.Equals(
                identifier.Identifier.ValueText,
                "String",
                StringComparison.Ordinal),
            _ => false
        };
    }

    private static AttributeSyntax? FindAttribute(MemberDeclarationSyntax member, string name)
    {
        foreach (AttributeListSyntax list in member.AttributeLists)
        {
            foreach (AttributeSyntax attribute in list.Attributes)
            {
                string simple = SimpleName(attribute.Name);
                if (string.Equals(simple, name, StringComparison.Ordinal) ||
                    string.Equals(simple, name + "Attribute", StringComparison.Ordinal))
                {
                    return attribute;
                }
            }
        }

        return null;
    }

    private static string SimpleName(NameSyntax name)
    {
        string text = name.ToString();
        int dot = text.LastIndexOf('.');
        return dot >= 0 ? text[(dot + 1)..] : text;
    }

    private static string? PositionalString(AttributeSyntax attribute, int index)
    {
        SeparatedSyntaxList<AttributeArgumentSyntax>? arguments = attribute.ArgumentList?.Arguments;
        if (arguments is null || arguments.Value.Count <= index)
        {
            return null;
        }

        AttributeArgumentSyntax argument = arguments.Value[index];
        return argument.NameEquals is null ? StringValue(argument.Expression) : null;
    }

    private static string? ReadString(
        AttributeSyntax? attribute,
        string name,
        ScanResult result,
        string file,
        SyntaxNode location)
    {
        ExpressionSyntax? expression = attribute is null ? null : NamedExpression(attribute, name);
        if (expression is null)
        {
            return null;
        }

        string? value = StringValue(expression);
        if (value is null)
        {
            AddError(result, file, location, $"'{SimpleName(attribute!.Name)}.{name}' must be a string literal.");
        }

        return value;
    }

    private static int? ReadInt(
        AttributeSyntax? attribute,
        string name,
        ScanResult result,
        string file,
        SyntaxNode location)
    {
        ExpressionSyntax? expression = attribute is null ? null : NamedExpression(attribute, name);
        if (expression is null)
        {
            return null;
        }

        if (expression is LiteralExpressionSyntax literal && literal.Token.Value is int value)
        {
            return value;
        }

        AddError(result, file, location, $"'{SimpleName(attribute!.Name)}.{name}' must be an integer literal.");
        return null;
    }

    private static IReadOnlyList<string>? ReadStringArray(
        AttributeSyntax? attribute,
        string name,
        ScanResult result,
        string file,
        SyntaxNode location)
    {
        ExpressionSyntax? expression = attribute is null ? null : NamedExpression(attribute, name);
        if (expression is null)
        {
            return null;
        }

        if (expression is CollectionExpressionSyntax collection)
        {
            var collectionValues = new List<string>();
            foreach (CollectionElementSyntax element in collection.Elements)
            {
                if (element is not ExpressionElementSyntax item)
                {
                    AddError(
                        result,
                        file,
                        location,
                        $"'{SimpleName(attribute!.Name)}.{name}' does not support spread elements.");
                    return null;
                }

                string? value = StringValue(item.Expression);
                if (value is null)
                {
                    AddError(
                        result,
                        file,
                        location,
                        $"'{SimpleName(attribute!.Name)}.{name}' must contain string literals.");
                    return null;
                }

                collectionValues.Add(value);
            }

            return collectionValues;
        }

        InitializerExpressionSyntax? initializer = expression switch
        {
            ArrayCreationExpressionSyntax array => array.Initializer,
            ImplicitArrayCreationExpressionSyntax array => array.Initializer,
            _ => null
        };
        if (initializer is null)
        {
            AddError(
                result,
                file,
                location,
                $"'{SimpleName(attribute!.Name)}.{name}' must be an array of string literals.");
            return null;
        }

        var values = new List<string>();
        foreach (ExpressionSyntax element in initializer.Expressions)
        {
            string? value = StringValue(element);
            if (value is null)
            {
                AddError(
                    result,
                    file,
                    location,
                    $"'{SimpleName(attribute!.Name)}.{name}' must be an array of string literals.");
                return null;
            }

            values.Add(value);
        }

        return values;
    }

    private static ExpressionSyntax? NamedExpression(AttributeSyntax attribute, string name)
    {
        SeparatedSyntaxList<AttributeArgumentSyntax>? arguments = attribute.ArgumentList?.Arguments;
        if (arguments is null)
        {
            return null;
        }

        foreach (AttributeArgumentSyntax argument in arguments.Value)
        {
            if (string.Equals(argument.NameEquals?.Name.Identifier.ValueText, name, StringComparison.Ordinal))
            {
                return argument.Expression;
            }
        }

        return null;
    }

    private static string? StringValue(ExpressionSyntax? expression)
    {
        return expression is LiteralExpressionSyntax literal && literal.Token.Value is string value
            ? value
            : null;
    }

    private static void AddError(ScanResult result, string file, SyntaxNode node, string message)
    {
        int line = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
        result.Diagnostics.Add(new ScanDiagnostic(file, line, message));
    }
}

internal sealed class ScanResult
{
    public List<CatalogDeclaration> Catalogs { get; } = [];

    public List<ScanDiagnostic> Diagnostics { get; } = [];

    public bool HasErrors => Diagnostics.Count > 0;

    public CatalogDeclaration GetOrAddCatalog(string @namespace, string clan)
    {
        CatalogDeclaration? existing = Catalogs.FirstOrDefault(catalog =>
            string.Equals(catalog.Namespace, @namespace, StringComparison.Ordinal) &&
            string.Equals(catalog.Clan, clan, StringComparison.Ordinal));
        if (existing is not null)
        {
            return existing;
        }

        var catalog = new CatalogDeclaration(@namespace, clan);
        Catalogs.Add(catalog);
        return catalog;
    }
}

internal sealed class ScanDiagnostic(string file, int line, string message)
{
    public string File { get; } = file;

    public int Line { get; } = line;

    public string Message { get; } = message;

    public override string ToString()
    {
        return $"{File}({Line}): error: {Message}";
    }
}

internal sealed class CatalogDeclaration(string @namespace, string clan)
{
    public string Namespace { get; } = @namespace;

    public string Clan { get; } = clan;

    public string? File { get; set; }

    public int? Line { get; set; }

    public string? SourceLanguage { get; set; }

    public string? DefaultType { get; set; }

    public string? Title { get; set; }

    public string? Info { get; set; }

    public string? Standard { get; set; }

    public List<string> Dependencies { get; } = [];

    public List<GroupDeclaration> Groups { get; } = [];

    public GroupDeclaration GetOrAddGroup(string path)
    {
        GroupDeclaration? existing =
            Groups.FirstOrDefault(group => string.Equals(group.Path, path, StringComparison.Ordinal));
        if (existing is not null)
        {
            return existing;
        }

        var group = new GroupDeclaration(path);
        Groups.Add(group);
        return group;
    }
}

internal sealed class GroupDeclaration(string path)
{
    public string Path { get; } = path;

    public string? Type { get; set; }

    public string? Context { get; set; }

    public int? MaxWidth { get; set; }

    public List<string> Emotions { get; } = [];

    public List<MessageDeclaration> Messages { get; } = [];
}

internal sealed class MessageDeclaration
{
    public string File { get; init; } = string.Empty;

    public int Line { get; init; }

    public string Id { get; init; } = string.Empty;

    public string Source { get; init; } = string.Empty;

    public string? Type { get; init; }

    public string? Context { get; init; }

    public int? MaxWidth { get; init; }

    public List<string> Emotions { get; init; } = [];

    public string Reference { get; init; } = string.Empty;
}
