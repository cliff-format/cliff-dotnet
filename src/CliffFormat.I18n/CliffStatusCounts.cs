namespace CliffFormat.I18n;

/// <summary>
///     Counts entries by status.
/// </summary>
public sealed class CliffStatusCounts
{
    private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);

    internal CliffStatusCounts()
    {
    }

    /// <summary>
    ///     Gets the number of entries in the <c>initial</c> state.
    /// </summary>
    public int Initial => Get("initial");

    /// <summary>
    ///     Gets the number of entries in the <c>translated</c> state.
    /// </summary>
    public int Translated => Get("translated");

    /// <summary>
    ///     Gets the number of entries in the <c>reviewed</c> state.
    /// </summary>
    public int Reviewed => Get("reviewed");

    /// <summary>
    ///     Gets the number of entries in the <c>final</c> state.
    /// </summary>
    public int Final => Get("final");

    /// <summary>
    ///     Gets the total number of counted entries.
    /// </summary>
    public int Total { get; private set; }

    /// <summary>
    ///     Gets the count for a status tag.
    /// </summary>
    /// <param name="status">The status tag.</param>
    /// <returns>The count, or zero.</returns>
    public int Get(string status)
    {
        return _counts.TryGetValue(status, out int count) ? count : 0;
    }

    internal void Add(string? status)
    {
        string key = string.IsNullOrEmpty(status) ? "initial" : status!;
        _counts[key] = Get(key) + 1;
        Total++;
    }
}
