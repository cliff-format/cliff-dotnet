using System.Globalization;
using System.Text;

namespace CliffFormat.I18n;

internal enum IcuDateStyle
{
    Date,
    Time,
    DateTime
}

internal static class IcuDateFormatter
{
    public static string Format(
        object? value,
        IReadOnlyDictionary<string, string> options,
        CultureInfo culture,
        IcuDateStyle style)
    {
        DateTimeOffset moment = ToDateTimeOffset(value);
        string? timeZone = GetOption(options, "timeZone");
        if (!string.IsNullOrEmpty(timeZone))
        {
            try
            {
                moment = TimeZoneInfo.ConvertTime(moment, TimeZoneInfo.FindSystemTimeZoneById(timeZone));
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        string? dateStyle = GetOption(options, "dateStyle");
        string? timeStyle = GetOption(options, "timeStyle");
        if (dateStyle is null && timeStyle is null && HasComponentOptions(options))
        {
            return FormatComponents(moment, options, culture, style);
        }

        string date = dateStyle is null && style == IcuDateStyle.Time
            ? string.Empty
            : moment.ToString(DatePattern(dateStyle ?? "medium", culture), culture);
        string time = timeStyle is null && style == IcuDateStyle.Date
            ? string.Empty
            : moment.ToString(TimePattern(timeStyle ?? "medium", culture), culture);

        return style switch
        {
            IcuDateStyle.Date => date,
            IcuDateStyle.Time => time,
            _ => (date + " " + time).Trim()
        };
    }

    private static string FormatComponents(
        DateTimeOffset moment,
        IReadOnlyDictionary<string, string> options,
        CultureInfo culture,
        IcuDateStyle style)
    {
        var pattern = new StringBuilder();
        bool date = style != IcuDateStyle.Time;
        bool time = style != IcuDateStyle.Date;

        if (date)
        {
            AppendDate(pattern, options);
        }

        if (time)
        {
            if (pattern.Length > 0)
            {
                pattern.Append(' ');
            }

            AppendTime(pattern, options, culture);
        }

        return moment.ToString(pattern.ToString(), culture);
    }

    private static void AppendDate(StringBuilder pattern, IReadOnlyDictionary<string, string> options)
    {
        string? weekday = GetOption(options, "weekday");
        if (weekday is not null)
        {
            pattern.Append(weekday == "long" ? "dddd" : "ddd").Append(' ');
        }

        string? day = GetOption(options, "day");
        string? month = GetOption(options, "month");
        string? year = GetOption(options, "year");
        if (day is not null)
        {
            pattern.Append(day == "2-digit" ? "dd" : "d");
        }

        if (month is not null)
        {
            if (pattern.Length > 0 && day is not null)
            {
                pattern.Append(' ');
            }

            pattern.Append(month switch
            {
                "2-digit" => "MM",
                "long" => "MMMM",
                "short" => "MMM",
                "narrow" => "MMMM",
                _ => "M"
            });
        }

        if (year is not null)
        {
            if (pattern.Length > 0)
            {
                pattern.Append(' ');
            }

            pattern.Append(year == "2-digit" ? "yy" : "yyyy");
        }
    }

    private static void AppendTime(
        StringBuilder pattern,
        IReadOnlyDictionary<string, string> options,
        CultureInfo culture)
    {
        bool hour12 = GetBool(options, "hour12", !culture.DateTimeFormat.ShortTimePattern.Contains("H"));
        string? hour = GetOption(options, "hour");
        if (hour is not null)
        {
            pattern.Append(hour == "2-digit" ? hour12 ? "hh" : "HH" : hour12 ? "h" : "H");
        }

        string? minute = GetOption(options, "minute");
        if (minute is not null)
        {
            if (pattern.Length > 0)
            {
                pattern.Append(':');
            }

            pattern.Append(minute == "2-digit" ? "mm" : "m");
        }

        string? second = GetOption(options, "second");
        if (second is not null)
        {
            if (pattern.Length > 0)
            {
                pattern.Append(':');
            }

            pattern.Append(second == "2-digit" ? "ss" : "s");
        }

        if (hour12 && hour is not null)
        {
            pattern.Append(' ').Append('t');
        }

        string? timeZoneName = GetOption(options, "timeZoneName");
        if (timeZoneName is not null)
        {
            pattern.Append(' ').Append("zzz");
        }
    }

    private static bool HasComponentOptions(IReadOnlyDictionary<string, string> options)
    {
        return options.ContainsKey("year") ||
               options.ContainsKey("month") ||
               options.ContainsKey("day") ||
               options.ContainsKey("weekday") ||
               options.ContainsKey("hour") ||
               options.ContainsKey("minute") ||
               options.ContainsKey("second");
    }

    private static string DatePattern(string style, CultureInfo culture)
    {
        return style switch
        {
            "long" or "full" => culture.DateTimeFormat.LongDatePattern,
            _ => culture.DateTimeFormat.ShortDatePattern
        };
    }

    private static string TimePattern(string style, CultureInfo culture)
    {
        return style switch
        {
            "long" or "full" => culture.DateTimeFormat.LongTimePattern,
            _ => culture.DateTimeFormat.ShortTimePattern
        };
    }

    private static DateTimeOffset ToDateTimeOffset(object? value)
    {
        return value switch
        {
            null => DateTimeOffset.MinValue,
            DateTimeOffset offset => offset,
            DateTime date => new DateTimeOffset(date),
            string text when DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None,
                out DateTimeOffset parsed) => parsed,
            _ => new DateTimeOffset(Convert.ToDateTime(value, CultureInfo.InvariantCulture))
        };
    }

    private static string? GetOption(IReadOnlyDictionary<string, string> options, string name)
    {
        return options.TryGetValue(name, out string? value) ? value : null;
    }

    private static bool GetBool(IReadOnlyDictionary<string, string> options, string name, bool fallback)
    {
        return options.TryGetValue(name, out string? value) && bool.TryParse(value, out bool parsed)
            ? parsed
            : fallback;
    }
}
