using System.Globalization;

namespace CliffFormat.I18n;

internal static class IcuNumberSkeleton
{
    public static string Format(string skeleton, decimal value, CultureInfo culture)
    {
        string lower = skeleton.Trim().ToLowerInvariant();
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        if (lower.StartsWith("percent", StringComparison.Ordinal))
        {
            return IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.Percent);
        }

        if (lower.StartsWith("currency/", StringComparison.Ordinal))
        {
            options["currency"] = skeleton.Substring("currency/".Length);
            return IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.CurrencyMajor);
        }

        if (lower.StartsWith("unit/", StringComparison.Ordinal))
        {
            options["unit"] = skeleton.Substring("unit/".Length);
            return IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.Unit);
        }

        if (lower.StartsWith("compact-short", StringComparison.Ordinal) ||
            lower.StartsWith("compact-long", StringComparison.Ordinal))
        {
            options["notation"] = "compact";
            options["compactDisplay"] = lower.StartsWith("compact-long", StringComparison.Ordinal) ? "long" : "short";
            return IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.Decimal);
        }

        if (lower.StartsWith("scientific", StringComparison.Ordinal))
        {
            options["notation"] = "scientific";
            return IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.Decimal);
        }

        if (lower.StartsWith("engineering", StringComparison.Ordinal))
        {
            options["notation"] = "engineering";
            return IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.Decimal);
        }

        if (lower.Contains('.') || lower.Contains('0') || lower.Contains('#'))
        {
            ParseFraction(lower, options);
        }

        return IcuNumberFormatter.Format(value, options, culture, IcuNumberStyle.Decimal);
    }

    private static void ParseFraction(string skeleton, Dictionary<string, string> options)
    {
        int dot = skeleton.IndexOf('.');
        if (dot < 0)
        {
            return;
        }

        string integer = skeleton.Substring(0, dot);
        string fraction = skeleton.Substring(dot + 1);
        if (integer.Length > 0)
        {
            options["minimumIntegerDigits"] = Math.Max(1, integer.Length).ToString(CultureInfo.InvariantCulture);
        }

        int min = 0;
        int max = 0;
        foreach (char character in fraction)
        {
            if (character == '0')
            {
                min++;
                max++;
            }
            else if (character == '#')
            {
                max++;
            }
        }

        options["minimumFractionDigits"] = min.ToString(CultureInfo.InvariantCulture);
        options["maximumFractionDigits"] = max.ToString(CultureInfo.InvariantCulture);
    }
}

internal static class IcuDateSkeleton
{
    public static string Format(string skeleton, DateTime value, CultureInfo culture)
    {
        string pattern = ToPattern(skeleton);
        return value.ToString(pattern, culture);
    }

    public static string ToPattern(string skeleton)
    {
        var date = new List<string>();
        var time = new List<string>();
        bool meridiem = false;
        bool zone = false;
        int index = 0;
        while (index < skeleton.Length)
        {
            char current = skeleton[index];
            int run = 1;
            while (index + run < skeleton.Length && skeleton[index + run] == current)
            {
                run++;
            }

            switch (current)
            {
                case 'y':
                    date.Add(run >= 2 ? "yy" : "yyyy");
                    break;
                case 'M':
                    date.Add(run >= 4 ? "MMMM" : run == 3 ? "MMM" : run == 2 ? "MM" : "M");
                    break;
                case 'd':
                    date.Add(run >= 2 ? "dd" : "d");
                    break;
                case 'E':
                    date.Add(run >= 4 ? "dddd" : "ddd");
                    break;
                case 'H':
                    time.Add(run >= 2 ? "HH" : "H");
                    break;
                case 'h':
                    time.Add(run >= 2 ? "hh" : "h");
                    break;
                case 'm':
                    time.Add(run >= 2 ? "mm" : "mm");
                    break;
                case 's':
                    time.Add(run >= 2 ? "ss" : "ss");
                    break;
                case 'a':
                    meridiem = true;
                    break;
                case 'z':
                    zone = true;
                    break;
            }

            index += run;
        }

        string datePart = string.Join(" ", date);
        string timePart = string.Join(":", time);
        if (meridiem && timePart.Length > 0)
        {
            timePart += " t";
        }

        if (zone)
        {
            timePart = timePart.Length == 0 ? "zzz" : timePart + " zzz";
        }

        if (datePart.Length == 0)
        {
            return timePart;
        }

        return timePart.Length == 0 ? datePart : datePart + " " + timePart;
    }
}
