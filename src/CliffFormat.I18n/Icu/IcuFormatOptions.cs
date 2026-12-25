using System.Globalization;

namespace CliffFormat.I18n;

/// <summary>
///     Configures ICU formatting.
/// </summary>
public sealed class IcuFormatOptions
{
    /// <summary>
    ///     Gets or sets the locale used for formatting. The default is <c>en-US</c>.
    /// </summary>
    public string Locale { get; set; } = "en-US";

    /// <summary>
    ///     Gets or sets whether formatted expression values are wrapped in Unicode
    ///     bidi isolates. The default is <see langword="false" />.
    /// </summary>
    public bool BidiIsolation { get; set; }

    /// <summary>
    ///     Gets the function registry. It contains the built-in MessageFormat 2
    ///     functions and accepts custom registrations.
    /// </summary>
    public IcuFunctionRegistry Functions { get; set; } = IcuFunctionRegistry.CreateDefault();

    internal IcuDialect? Dialect { get; set; }

    internal CultureInfo Culture
    {
        get
        {
            try
            {
                return CultureInfo.GetCultureInfo(Locale);
            }
            catch (CultureNotFoundException)
            {
                throw new IcuFormatException("Unknown locale '" + Locale + "'.");
            }
        }
    }

    /// <summary>
    ///     Creates options for a locale.
    /// </summary>
    /// <param name="locale">The BCP 47 language tag.</param>
    public static IcuFormatOptions ForLocale(string locale)
    {
        return new IcuFormatOptions { Locale = locale };
    }
}
