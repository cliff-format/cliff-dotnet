namespace CliffFormat.Converters;

/// <summary>Represents one foreign resource entry before CLIFF key mapping.</summary>
public sealed record ResourceEntry(
    string Key,
    string? Source,
    string? Target,
    string? Status = null,
    string? Type = null,
    string? Context = null);
