using System.Globalization;
using System.Text.RegularExpressions;

namespace CliffFormat.I18n;

/// <summary>
///     Formats ICU MessageFormat 1 and MessageFormat 2 strings.
/// </summary>
public static class IcuMessageFormat
{
    private static readonly Regex Mf2Directive = new(
        @"(^|[\s.])\.(input|local|match)\b",
        RegexOptions.CultureInvariant);

    private static readonly Regex Mf2Variable = new(
        @"\{\s*\$[A-Za-z_]",
        RegexOptions.CultureInvariant);

    private static readonly Regex Mf2Markup = new(
        @"\{[#/][A-Za-z]",
        RegexOptions.CultureInvariant);

    private static readonly Regex Mf1Type = new(
        @"\{\s*[A-Za-z_][A-Za-z0-9_-]*\s*,\s*(plural|select|selectordinal|number|date|time)\b",
        RegexOptions.CultureInvariant);

    private static readonly Regex Mf1Argument = new(
        @"\{\s*([A-Za-z_][A-Za-z0-9_-]*)\s*[,}]",
        RegexOptions.CultureInvariant);

    private static readonly Regex Mf2Argument = new(
        @"\{\s*\$([A-Za-z_][A-Za-z0-9_-]*)",
        RegexOptions.CultureInvariant);

    private static readonly IReadOnlyDictionary<string, object?> EmptyParameters =
        new Dictionary<string, object?>(StringComparer.Ordinal);

    /// <summary>
    ///     Detects the dialect of a message.
    /// </summary>
    /// <param name="message">The message text.</param>
    public static IcuDialect DetectDialect(string message)
    {
        if (message is null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        if (Mf2Directive.IsMatch(message) || Mf2Variable.IsMatch(message))
        {
            return IcuDialect.MessageFormat2;
        }

        // A plural or select body may contain '#', which also looks like markup.
        // The typed argument is the stronger signal.
        if (Mf1Type.IsMatch(message))
        {
            return IcuDialect.MessageFormat1;
        }

        if (Mf2Markup.IsMatch(message) || message.Contains("{{") || message.Contains("}}"))
        {
            return IcuDialect.MessageFormat2;
        }

        return message.IndexOf('{') >= 0 || message.IndexOf('}') >= 0
            ? IcuDialect.MessageFormat1
            : IcuDialect.Plain;
    }

    /// <summary>
    ///     Returns the argument names referenced by a message.
    /// </summary>
    /// <param name="message">The message text.</param>
    /// <param name="dialect">The dialect.</param>
    public static IReadOnlyList<string> ArgumentNames(string message, IcuDialect dialect)
    {
        if (message is null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        var names = new List<string>();
        Regex pattern = dialect == IcuDialect.MessageFormat2 ? Mf2Argument : Mf1Argument;
        foreach (Match match in pattern.Matches(message))
        {
            string name = match.Groups[1].Value;
            if (!names.Contains(name))
            {
                names.Add(name);
            }
        }

        return names.AsReadOnly();
    }

    /// <summary>
    ///     Formats a message.
    /// </summary>
    /// <param name="message">The message text.</param>
    /// <param name="parameters">The format parameters.</param>
    /// <param name="locale">The locale.</param>
    public static string Format(
        string message,
        IReadOnlyDictionary<string, object?>? parameters = null,
        string locale = "en-US")
    {
        return Format(message, parameters, IcuFormatOptions.ForLocale(locale));
    }

    /// <summary>
    ///     Formats a message with explicit options.
    /// </summary>
    /// <param name="message">The message text.</param>
    /// <param name="parameters">The format parameters.</param>
    /// <param name="options">The format options.</param>
    public static string Format(
        string message,
        IReadOnlyDictionary<string, object?>? parameters,
        IcuFormatOptions options)
    {
        if (message is null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        CultureInfo culture = options.Culture;
        IReadOnlyDictionary<string, object?> values = parameters ?? EmptyParameters;
        return (options.Dialect ?? DetectDialect(message)) switch
        {
            IcuDialect.Plain => message,
            IcuDialect.MessageFormat1 => Mf1Formatter.Format(message, values, culture),
            IcuDialect.MessageFormat2 => Mf2Formatter.Format(message, values, options),
            _ => message
        };
    }

    /// <summary>
    ///     Formats a message as parts.
    /// </summary>
    /// <param name="message">The message text.</param>
    /// <param name="parameters">The format parameters.</param>
    /// <param name="locale">The locale.</param>
    public static IReadOnlyList<MessagePart> FormatToParts(
        string message,
        IReadOnlyDictionary<string, object?>? parameters = null,
        string locale = "en-US")
    {
        return FormatToParts(message, parameters, IcuFormatOptions.ForLocale(locale));
    }

    /// <summary>
    ///     Formats a message as parts with explicit options.
    /// </summary>
    /// <param name="message">The message text.</param>
    /// <param name="parameters">The format parameters.</param>
    /// <param name="options">The format options.</param>
    public static IReadOnlyList<MessagePart> FormatToParts(
        string message,
        IReadOnlyDictionary<string, object?>? parameters,
        IcuFormatOptions options)
    {
        if (message is null)
        {
            throw new ArgumentNullException(nameof(message));
        }

        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        CultureInfo culture = options.Culture;
        IReadOnlyDictionary<string, object?> values = parameters ?? EmptyParameters;
        return (options.Dialect ?? DetectDialect(message)) switch
        {
            IcuDialect.Plain => [new MessagePart(MessagePartKind.Literal, message)],
            IcuDialect.MessageFormat1 => Mf1Formatter.FormatToParts(message, values, culture),
            IcuDialect.MessageFormat2 => Mf2Formatter.FormatToParts(message, values, options),
            _ => [new MessagePart(MessagePartKind.Literal, message)]
        };
    }
}
