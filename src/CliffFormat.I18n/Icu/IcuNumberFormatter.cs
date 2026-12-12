using System.Globalization;
using System.Text;

namespace CliffFormat.I18n;

internal enum IcuNumberStyle
{
    Decimal,
    Integer,
    Offset,
    Currency,
    CurrencyMajor,
    Percent,
    Unit
}

internal static class IcuNumberFormatter
{
    private static readonly Dictionary<string, string> UnitSymbols = new(StringComparer.OrdinalIgnoreCase)
    {
        ["meter"] = "m",
        ["kilometer"] = "km",
        ["mile"] = "mi",
        ["foot"] = "ft",
        ["inch"] = "in",
        ["centimeter"] = "cm",
        ["millimeter"] = "mm",
        ["kilogram"] = "kg",
        ["gram"] = "g",
        ["milligram"] = "mg",
        ["liter"] = "L",
        ["milliliter"] = "mL",
        ["second"] = "s",
        ["minute"] = "min",
        ["hour"] = "h",
        ["day"] = "d",
        ["week"] = "wk",
        ["month"] = "mo",
        ["year"] = "yr",
        ["celsius"] = "\u00b0C",
        ["fahrenheit"] = "\u00b0F",
        ["byte"] = "B",
        ["kilobyte"] = "kB",
        ["megabyte"] = "MB",
        ["gigabyte"] = "GB",
        ["terabyte"] = "TB",
        ["percent"] = "%"
    };

    public static string Format(
        object? value,
        IReadOnlyDictionary<string, string> options,
        CultureInfo culture,
        IcuNumberStyle style)
    {
        decimal number = Mf1Formatter.ToDecimal(value);
        if (style == IcuNumberStyle.Offset)
        {
            number += GetDecimal(options, "add", 0m);
            style = IcuNumberStyle.Decimal;
        }

        if (style == IcuNumberStyle.Percent)
        {
            number *= 100m;
        }

        if (style is IcuNumberStyle.Currency or IcuNumberStyle.CurrencyMajor)
        {
            string code = GetOption(options, "currency") ?? culture.NumberFormat.CurrencySymbol;
            int digits = GetInt(options, "fractionDigits", DefaultCurrencyDigits(code));
            decimal amount = style == IcuNumberStyle.Currency ? number / Pow10(digits) : number;
            string body = FormatCore(amount, options, culture, digits, digits);
            return WrapCurrency(body, code, amount < 0m, culture, options);
        }

        string formatted = style == IcuNumberStyle.Integer
            ? FormatCore(number, options, culture, 0, 0)
            : FormatCore(number, options, culture, null, null);
        if (style == IcuNumberStyle.Unit)
        {
            string unit = GetOption(options, "unit") ?? "unit";
            string symbol = UnitSymbols.TryGetValue(unit, out string? mapped) ? mapped : unit;
            formatted = formatted + " " + symbol;
        }
        else if (style == IcuNumberStyle.Percent)
        {
            formatted += culture.NumberFormat.PercentSymbol;
        }

        return ApplySignDisplay(formatted, number, options, culture);
    }

    private static string FormatCore(
        decimal number,
        IReadOnlyDictionary<string, string> options,
        CultureInfo culture,
        int? defaultMinFraction,
        int? defaultMaxFraction)
    {
        bool grouping = GetGrouping(options);
        string notation = GetOption(options, "notation") ?? "standard";
        int minInteger = Math.Max(1, GetInt(options, "minimumIntegerDigits", 1));
        int minFraction = GetInt(options, "minimumFractionDigits", defaultMinFraction ?? 0);
        int maxFraction = GetInt(options, "maximumFractionDigits", defaultMaxFraction ?? 3);
        if (maxFraction < minFraction)
        {
            maxFraction = minFraction;
        }

        int minSignificant = GetInt(options, "minimumSignificantDigits", 0);
        int maxSignificant = GetInt(options, "maximumSignificantDigits", 0);

        if (minSignificant > 0 || maxSignificant > 0)
        {
            int precision = Math.Max(minSignificant, maxSignificant > 0 ? maxSignificant : minSignificant);
            return number.ToString("G" + precision.ToString(CultureInfo.InvariantCulture), culture);
        }

        if (string.Equals(notation, "scientific", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(notation, "engineering", StringComparison.OrdinalIgnoreCase))
        {
            return number.ToString("E" + maxFraction.ToString(CultureInfo.InvariantCulture), culture);
        }

        if (string.Equals(notation, "compact", StringComparison.OrdinalIgnoreCase))
        {
            return FormatCompact(number, options, culture, minFraction, maxFraction);
        }

        var format = new StringBuilder();
        format.Append(grouping ? "#,##0" : "0");
        if (maxFraction > 0)
        {
            format.Append('.');
            for (int index = 0; index < maxFraction; index++)
            {
                format.Append(index < minFraction ? '0' : '#');
            }
        }

        string text = number.ToString(format.ToString(), culture);
        return PadInteger(text, minInteger, grouping, culture);
    }

    private static string FormatCompact(
        decimal number,
        IReadOnlyDictionary<string, string> options,
        CultureInfo culture,
        int minFraction,
        int maxFraction)
    {
        decimal absolute = Math.Abs(number);
        decimal divisor = 1m;
        string shortSuffix = string.Empty;
        string longSuffix = string.Empty;
        if (absolute >= 1_000_000_000_000m)
        {
            divisor = 1_000_000_000_000m;
            shortSuffix = "T";
            longSuffix = " trillion";
        }
        else if (absolute >= 1_000_000_000m)
        {
            divisor = 1_000_000_000m;
            shortSuffix = "B";
            longSuffix = " billion";
        }
        else if (absolute >= 1_000_000m)
        {
            divisor = 1_000_000m;
            shortSuffix = "M";
            longSuffix = " million";
        }
        else if (absolute >= 1_000m)
        {
            divisor = 1_000m;
            shortSuffix = "K";
            longSuffix = " thousand";
        }

        decimal scaled = number / divisor;
        string body = scaled.ToString("0." + new string('#', Math.Max(0, maxFraction)), culture);
        bool longForm = string.Equals(GetOption(options, "compactDisplay"), "long", StringComparison.OrdinalIgnoreCase);
        return body + (longForm ? longSuffix : shortSuffix);
    }

    private static string PadInteger(string text, int minimumDigits, bool grouping, CultureInfo culture)
    {
        if (minimumDigits <= 1)
        {
            return text;
        }

        int signIndex = text.StartsWith("-", StringComparison.Ordinal) ? 1 : 0;
        int end = text.IndexOf(culture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal);
        if (end < 0)
        {
            end = text.Length;
        }

        string integer = text.Substring(signIndex, end - signIndex)
            .Replace(culture.NumberFormat.NumberGroupSeparator, string.Empty);
        if (integer.Length >= minimumDigits)
        {
            return text;
        }

        string padded = integer.PadLeft(minimumDigits, '0');
        if (grouping)
        {
            padded = Group(padded, culture.NumberFormat.NumberGroupSeparator);
        }

        return text.Substring(0, signIndex) + padded + text.Substring(end);
    }

    private static string Group(string digits, string separator)
    {
        var builder = new StringBuilder(digits.Length + digits.Length / 3);
        for (int index = 0; index < digits.Length; index++)
        {
            if (index > 0 && (digits.Length - index) % 3 == 0)
            {
                builder.Append(separator);
            }

            builder.Append(digits[index]);
        }

        return builder.ToString();
    }

    private static string WrapCurrency(
        string body,
        string currencyCode,
        bool negative,
        CultureInfo culture,
        IReadOnlyDictionary<string, string> options)
    {
        string symbol = currencyCode;
        try
        {
            var region = new RegionInfo(currencyCode);
            symbol = string.Equals(GetOption(options, "currencyDisplay"), "code", StringComparison.OrdinalIgnoreCase)
                ? region.ISOCurrencySymbol
                : region.CurrencySymbol;
        }
        catch (ArgumentException)
        {
        }

        string digits = body.TrimStart('-');
        int pattern = negative
            ? culture.NumberFormat.CurrencyNegativePattern
            : culture.NumberFormat.CurrencyPositivePattern;
        string sign = negative ? "-" : string.Empty;
        return pattern switch
        {
            0 => sign + symbol + digits,
            1 => sign + digits + symbol,
            2 => sign + symbol + " " + digits,
            3 => sign + digits + " " + symbol,
            4 => "(" + symbol + digits + ")",
            5 => "(" + digits + symbol + ")",
            6 => symbol + sign + digits,
            7 => digits + sign + symbol,
            8 => symbol + " " + sign + digits,
            9 => digits + " " + sign + symbol,
            10 => sign + digits + " " + symbol,
            11 => sign + symbol + " " + digits,
            12 => sign + symbol + digits,
            13 => sign + digits + symbol,
            14 => "(" + symbol + " " + digits + ")",
            15 => "(" + digits + " " + symbol + ")",
            _ => sign + symbol + digits
        };
    }

    private static string ApplySignDisplay(
        string formatted,
        decimal number,
        IReadOnlyDictionary<string, string> options,
        CultureInfo culture)
    {
        string display = GetOption(options, "signDisplay") ?? "auto";
        if (string.Equals(display, "never", StringComparison.OrdinalIgnoreCase))
        {
            return formatted.TrimStart('-');
        }

        if (number > 0m &&
            (string.Equals(display, "always", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(display, "exceptZero", StringComparison.OrdinalIgnoreCase)))
        {
            return culture.NumberFormat.PositiveSign + formatted;
        }

        return formatted;
    }

    private static bool GetGrouping(IReadOnlyDictionary<string, string> options)
    {
        if (!options.TryGetValue("useGrouping", out string? value))
        {
            return true;
        }

        return !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) &&
               !string.Equals(value, "never", StringComparison.OrdinalIgnoreCase);
    }

    private static string? GetOption(IReadOnlyDictionary<string, string> options, string name)
    {
        return options.TryGetValue(name, out string? value) ? value : null;
    }

    private static int GetInt(IReadOnlyDictionary<string, string> options, string name, int fallback)
    {
        return options.TryGetValue(name, out string? value) &&
               int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : fallback;
    }

    private static decimal GetDecimal(IReadOnlyDictionary<string, string> options, string name, decimal fallback)
    {
        return options.TryGetValue(name, out string? value) &&
               decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsed)
            ? parsed
            : fallback;
    }

    private static int DefaultCurrencyDigits(string currencyCode)
    {
        return currencyCode switch
        {
            "JPY" or "KRW" or "VND" or "CLP" or "ISK" => 0,
            "BHD" or "KWD" or "OMR" or "TND" => 3,
            _ => 2
        };
    }

    private static decimal Pow10(int exponent)
    {
        decimal value = 1m;
        for (int index = 0; index < exponent; index++)
        {
            value *= 10m;
        }

        return value;
    }
}
