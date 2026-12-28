using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>The blocks a finding is about: how many, the box around them and the first of them.</summary>
/// <param name="Count">How many blocks.</param>
/// <param name="Min">The lowest corner of the box around them, x, y, z.</param>
/// <param name="Max">The highest corner, itself a block of the box, x, y, z.</param>
/// <param name="Listed">The first blocks, each x, y, z.</param>
public sealed record FoundBlocks(int Count, int[] Min, int[] Max, IReadOnlyList<int[]> Listed)
{
    /// <summary>The most blocks a finding lists where the caller states no number.</summary>
    public const int Most = 10;

    /// <summary>What a finding says of <paramref name="blocks"/>, or null for none.</summary>
    /// <param name="blocks">Every block, the first to list first.</param>
    /// <param name="most">The most blocks to list.</param>
    public static FoundBlocks? Of(IReadOnlyCollection<(int X, int Y, int Z)> blocks, int most = Most) => blocks.Count == 0 ? null
        : new(blocks.Count,
            [blocks.Min(block => block.X), blocks.Min(block => block.Y), blocks.Min(block => block.Z)],
            [blocks.Max(block => block.X), blocks.Max(block => block.Y), blocks.Max(block => block.Z)],
            [.. blocks.Take(most).Select(block => new[] { block.X, block.Y, block.Z })])
        { Columns = blocks.Select(block => (block.X, block.Z)).ToHashSet(), All = [.. blocks] };

    /// <summary>The places most of them lie in, the largest first; absent where nobody grouped them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<FoundPlace>? Places { get; init; }

    /// <summary>How many places they lie in; absent where nobody grouped them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PlaceCount { get; init; }

    /// <summary>All of them, listed or not.</summary>
    [JsonIgnore]
    public IReadOnlyList<(int X, int Y, int Z)> All { get; private init; } = [.. Listed.Select(block => (block[0], block[1], block[2]))];

    /// <summary>The columns of all of them, x and z, listed or not.</summary>
    [JsonIgnore]
    public IReadOnlySet<(int X, int Z)> Columns { get; private init; } = Listed.Select(block => (block[0], block[2])).ToHashSet();

    /// <summary>The count and the box in words: "3 blocks from (1, 2, 3) to (1, 4, 3)".</summary>
    [JsonIgnore]
    public string Words => $"{(Count == 1 ? "1 block" : $"{Count} blocks")} from ({string.Join(", ", Min)}) to ({string.Join(", ", Max)})";
}
