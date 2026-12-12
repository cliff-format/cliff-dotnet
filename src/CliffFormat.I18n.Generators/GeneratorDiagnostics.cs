using Microsoft.CodeAnalysis;

namespace CliffFormat.I18n.Generators;

internal static class GeneratorDiagnostics
{
    public static readonly DiagnosticDescriptor InvalidCatalog = new(
        "CLF2001",
        "Invalid CLIFF catalog file",
        "CLIFF file '{0}' could not be read for key generation: {1}",
        "CliffFormat.I18n",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}
