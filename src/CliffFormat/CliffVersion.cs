using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace CliffFormat;

/// <summary>
///     Identifies a CLIFF specification version, such as <c>1.1</c>.
/// </summary>
public readonly record struct CliffVersion : IComparable<CliffVersion>
{
    /// <summary>
    ///     Initializes a version from its major and minor components.
    /// </summary>
    public CliffVersion(int major, int minor)
    {
        Guard.NotNegative(major, nameof(major));
        Guard.NotNegative(minor, nameof(minor));

        Major = major;
        Minor = minor;
    }

    /// <summary>
    ///     Gets the major component.
    /// </summary>
    public int Major { get; }

    /// <summary>
    ///     Gets the minor component.
    /// </summary>
    public int Minor { get; }

    /// <summary>
    ///     Gets CLIFF 1.0.
    /// </summary>
    [SuppressMessage(
        "Naming",
        "CA1707:Identifiers should not contain underscores",
        Justification = "The underscore separates the major and minor version digits.")]
    public static CliffVersion V1_0 { get; } = new(1, 0);

    /// <summary>
    ///     Gets CLIFF 1.1.
    /// </summary>
    [SuppressMessage(
        "Naming",
        "CA1707:Identifiers should not contain underscores",
        Justification = "The underscore separates the major and minor version digits.")]
    public static CliffVersion V1_1 { get; } = new(1, 1);

    /// <summary>Gets CLIFF 1.2.</summary>
    [SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores",
        Justification = "Version components follow the existing API.")]
    public static CliffVersion V1_2 { get; } = new(1, 2);

    /// <summary>
    ///     Gets the version a new document declares.
    /// </summary>
    public static CliffVersion Current => V1_2;

    /// <summary>
    ///     Gets the versions this implementation accepts.
    /// </summary>
    public static IReadOnlyList<CliffVersion> Supported { get; } =
        new ReadOnlyCollection<CliffVersion>([V1_0, V1_1, V1_2]);

    /// <summary>
    ///     Gets whether this is a version this implementation accepts.
    /// </summary>
    public bool IsSupported => this == V1_0 || this == V1_1 || this == V1_2;

    /// <inheritdoc />
    public int CompareTo(CliffVersion other)
    {
        int major = Major.CompareTo(other.Major);
        return major != 0 ? major : Minor.CompareTo(other.Minor);
    }

    /// <summary>
    ///     Parses a supported version written as <c>major.minor</c> or
    ///     <c>major.minor.0</c>.
    /// </summary>
    /// <exception cref="FormatException">
    ///     The text is not a supported version.
    /// </exception>
    public static CliffVersion Parse(string text)
    {
        Guard.NotNull(text, nameof(text));

        if (TryParse(text, out CliffVersion version))
        {
            return version;
        }

        throw new FormatException(
            $"Invalid or unsupported CLIFF version '{text}'. Supported versions are 1.0, 1.1 and 1.2.");
    }

    /// <summary>
    ///     Attempts to parse a supported version.
    /// </summary>
    public static bool TryParse(string? text, out CliffVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string value = text!;
        string[] parts = value.Trim().Split('.');
        if (parts.Length is not (2 or 3))
        {
            return false;
        }

        if (!TryParsePart(parts[0], out int major) || !TryParsePart(parts[1], out int minor))
        {
            return false;
        }

        if (parts.Length == 3 && (!TryParsePart(parts[2], out int patch) || patch != 0))
        {
            return false;
        }

        var candidate = new CliffVersion(major, minor);
        if (!candidate.IsSupported)
        {
            return false;
        }

        version = candidate;
        return true;
    }

    /// <summary>
    ///     Returns whether one version precedes another.
    /// </summary>
    public static bool operator <(CliffVersion left, CliffVersion right)
    {
        return left.CompareTo(right) < 0;
    }

    /// <summary>
    ///     Returns whether one version precedes or equals another.
    /// </summary>
    public static bool operator <=(CliffVersion left, CliffVersion right)
    {
        return left.CompareTo(right) <= 0;
    }

    /// <summary>
    ///     Returns whether one version follows another.
    /// </summary>
    public static bool operator >(CliffVersion left, CliffVersion right)
    {
        return left.CompareTo(right) > 0;
    }

    /// <summary>
    ///     Returns whether one version follows or equals another.
    /// </summary>
    public static bool operator >=(CliffVersion left, CliffVersion right)
    {
        return left.CompareTo(right) >= 0;
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"{Major}.{Minor}";
    }

    private static bool TryParsePart(string text, out int value)
    {
        value = 0;
        if (text.Length == 0)
        {
            return false;
        }

        foreach (char character in text)
        {
            if (character is < '0' or > '9')
            {
                return false;
            }
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
