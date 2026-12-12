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
        true);

    public static readonly DiagnosticDescriptor MissingResourceBaseName = new(
        "CLF2002",
        "Missing RESX resource base name",
        "CliffI18nAccessorStyle is resources but CliffI18nResourceBaseName is empty",
        "CliffFormat.I18n",
        DiagnosticSeverity.Error,
        true);

    public static readonly DiagnosticDescriptor AmbiguousResourceBaseName = new(
        "CLF2003",
        "Ambiguous RESX resource base name",
        "CliffI18nResourceBaseName produces the same resource name for two catalogs; add a clan or namespace placeholder",
        "CliffFormat.I18n",
        DiagnosticSeverity.Error,
        true);
}
