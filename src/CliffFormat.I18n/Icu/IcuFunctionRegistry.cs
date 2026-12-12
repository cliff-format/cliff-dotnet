using System.Globalization;

namespace CliffFormat.I18n;

/// <summary>
///     Formats one MessageFormat 2 function value.
/// </summary>
/// <param name="value">The resolved operand.</param>
/// <param name="options">The resolved function options.</param>
/// <param name="culture">The formatting culture.</param>
public delegate string IcuFunctionFormatter(
    object? value,
    IReadOnlyDictionary<string, string> options,
    CultureInfo culture);

/// <summary>
///     Returns the selector keys for one MessageFormat 2 function.
/// </summary>
/// <param name="value">The resolved operand.</param>
/// <param name="culture">The formatting culture.</param>
public delegate IReadOnlyList<string> IcuFunctionSelector(object? value, CultureInfo culture);

/// <summary>
///     Maps MessageFormat 2 function names to formatters and selectors.
/// </summary>
public sealed class IcuFunctionRegistry
{
    private readonly Dictionary<string, Function> _functions = new(StringComparer.Ordinal);

    /// <summary>
    ///     Registers or replaces a function.
    /// </summary>
    /// <param name="name">The function name without the leading colon.</param>
    /// <param name="formatter">The formatter.</param>
    /// <param name="selector">The optional selector.</param>
    public void Register(string name, IcuFunctionFormatter formatter, IcuFunctionSelector? selector = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A function name cannot be empty.", nameof(name));
        }

        if (formatter is null)
        {
            throw new ArgumentNullException(nameof(formatter));
        }

        _functions[name] = new Function(formatter, selector);
    }

    /// <summary>
    ///     Returns whether a function is registered.
    /// </summary>
    /// <param name="name">The function name.</param>
    public bool Contains(string name)
    {
        return _functions.ContainsKey(name);
    }

    /// <summary>
    ///     Creates the registry with the built-in MessageFormat 2 functions.
    /// </summary>
    public static IcuFunctionRegistry CreateDefault()
    {
        var registry = new IcuFunctionRegistry();
        IcuBuiltInFunctions.Register(registry);
        return registry;
    }

    internal bool TryFormat(
        string name,
        object? value,
        IReadOnlyDictionary<string, string> options,
        CultureInfo culture,
        out string result)
    {
        if (_functions.TryGetValue(name, out Function? function))
        {
            result = function.Formatter(value, options, culture);
            return true;
        }

        result = string.Empty;
        return false;
    }

    internal IReadOnlyList<string> Select(string name, object? value, CultureInfo culture)
    {
        return _functions.TryGetValue(name, out Function? function) && function.Selector is not null
            ? function.Selector(value, culture)
            : [Convert.ToString(value, culture) ?? string.Empty];
    }

    private sealed class Function(IcuFunctionFormatter formatter, IcuFunctionSelector? selector)
    {
        public IcuFunctionFormatter Formatter { get; } = formatter;

        public IcuFunctionSelector? Selector { get; } = selector;
    }
}

internal static class IcuBuiltInFunctions
{
    public static void Register(IcuFunctionRegistry registry)
    {
        registry.Register("string", static (value, _, culture) => Convert.ToString(value, culture) ?? string.Empty);
        registry.Register(
            "number",
            static (value, options, culture) =>
                IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.Decimal),
            static (value, culture) => [PluralRules.Select(culture.Name, Mf1Formatter.ToDecimal(value), false)]);
        registry.Register(
            "integer",
            static (value, options, culture) =>
                IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.Integer),
            static (value, culture) => [PluralRules.Select(culture.Name, Mf1Formatter.ToDecimal(value), false)]);
        registry.Register(
            "offset",
            static (value, options, culture) =>
                IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.Offset),
            static (value, culture) => [PluralRules.Select(culture.Name, Mf1Formatter.ToDecimal(value), false)]);
        registry.Register(
            "currency",
            static (value, options, culture) =>
                IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.Currency));
        registry.Register(
            "percent",
            static (value, options, culture) =>
                IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.Percent),
            static (value, culture) => [PluralRules.Select(culture.Name, Mf1Formatter.ToDecimal(value), false)]);
        registry.Register(
            "unit",
            static (value, options, culture) => IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.Unit),
            static (value, culture) => [PluralRules.Select(culture.Name, Mf1Formatter.ToDecimal(value), false)]);
        registry.Register(
            "date",
            static (value, options, culture) => IcuDateFormatter.Format(value, options, culture, IcuDateStyle.Date),
            static (value, _) => [Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty]);
        registry.Register(
            "time",
            static (value, options, culture) => IcuDateFormatter.Format(value, options, culture, IcuDateStyle.Time),
            static (value, _) => [Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty]);
        registry.Register(
            "datetime",
            static (value, options, culture) => IcuDateFormatter.Format(value, options, culture, IcuDateStyle.DateTime),
            static (value, _) => [Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty]);
    }
}
