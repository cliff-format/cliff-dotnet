using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CliffFormat.I18n.Generators;

/// <summary>
///     Reports literal entry keys that do not exist in the CLIFF catalog.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CliffKeyAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    ///     Describes a literal key that does not match any catalog entry.
    /// </summary>
    public static readonly DiagnosticDescriptor UnknownKey = new(
        "CLF1001",
        "Unknown CLIFF entry key",
        "The key '{0}' does not match any entry in the CLIFF catalog",
        "CliffFormat.I18n",
        DiagnosticSeverity.Warning,
        true);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [UnknownKey];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var index = CatalogIndex.Load(start.Options.AdditionalFiles);
            if (index is null || index.IsEmpty)
            {
                return;
            }

            start.RegisterSyntaxNodeAction(
                node => AnalyzeElementAccess(node, index),
                SyntaxKind.ElementAccessExpression);

            start.RegisterSyntaxNodeAction(
                node => AnalyzeInvocation(node, index),
                SyntaxKind.InvocationExpression);
        });
    }

    private static void AnalyzeElementAccess(SyntaxNodeAnalysisContext context, CatalogIndex index)
    {
        var access = (ElementAccessExpressionSyntax)context.Node;
        if (access.ArgumentList.Arguments.Count != 1)
        {
            return;
        }

        if (!IsCliffScope(context.SemanticModel.GetTypeInfo(access.Expression, context.CancellationToken).Type))
        {
            return;
        }

        string? key = GetConstantString(context, access.ArgumentList.Arguments[0].Expression);
        if (key is not null && !index.Contains(key))
        {
            context.ReportDiagnostic(Diagnostic.Create(UnknownKey, access.ArgumentList.Arguments[0].GetLocation(),
                key));
        }
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context, CatalogIndex index)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        if (invocation.ArgumentList.Arguments.Count == 0)
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol
            method)
        {
            return;
        }

        if (method.Name != "Render" || method.ContainingType?.ToDisplayString() != "CliffFormat.I18n.CliffScope")
        {
            return;
        }

        string? key = GetConstantString(context, invocation.ArgumentList.Arguments[0].Expression);
        if (key is not null && !index.Contains(key))
        {
            context.ReportDiagnostic(Diagnostic.Create(UnknownKey, invocation.ArgumentList.Arguments[0].GetLocation(),
                key));
        }
    }

    private static bool IsCliffScope(ITypeSymbol? type)
    {
        return type?.ToDisplayString() == "CliffFormat.I18n.CliffScope";
    }

    private static string? GetConstantString(SyntaxNodeAnalysisContext context, ExpressionSyntax expression)
    {
        Optional<object?> constant = context.SemanticModel.GetConstantValue(expression, context.CancellationToken);
        return constant.HasValue ? constant.Value as string : null;
    }

    private sealed class CatalogIndex
    {
        private readonly HashSet<string> _canonical = new(StringComparer.Ordinal);

        private CatalogIndex()
        {
        }

        public bool IsEmpty => _canonical.Count == 0;

        public static CatalogIndex? Load(ImmutableArray<AdditionalText> files)
        {
            var index = new CatalogIndex();
            bool any = false;
            foreach (AdditionalText file in files)
            {
                if (!file.Path.EndsWith(".cliff", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                any = true;
                var problems = new List<string>();
                foreach (CliffKeyInfo key in CliffCatalogReader.Read(file.GetText()?.ToString() ?? string.Empty,
                             problems))
                {
                    index._canonical.Add(key.Canonical);
                }
            }

            return any ? index : null;
        }

        public bool Contains(string key)
        {
            if (_canonical.Contains(key))
            {
                return true;
            }

            string normalized = key.Replace(':', '.').Replace('/', '.');
            foreach (string canonical in _canonical)
            {
                if (canonical.EndsWith("." + normalized, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
