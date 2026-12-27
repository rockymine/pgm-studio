using PgmStudio.Build.Masks;
using System.Text.Json.Serialization;
using PgmStudio.Build.Paint;

namespace PgmStudio.Build.Overlay;

/// <summary>The snow a theme lays on its ground.</summary>
public sealed record SnowFall
{
    /// <summary>The deepest a column of snow lies, in eighths of a block: two whole blocks.</summary>
    public const int Deepest = 16;

    /// <summary>The snow line: the lowest top course of the ground that takes snow, or null for every column.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Above { get; init; }

    /// <summary>How deep the snow lies over the smoothed ground, in eighths of a block.</summary>
    public int Depth { get; init; } = 2;

    /// <summary>How many columns to each side the ground is averaged over.</summary>
    public int Reach { get; init; } = 6;

    /// <summary>The masks of the columns the snow falls on.</summary>
    public IReadOnlyList<Mask> Masks() => Above is { } line ? [new HeightMask(From: line)] : [];
}
