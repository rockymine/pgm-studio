using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>How far the rock under a floating layer hangs below its top: <see cref="Edge"/> blocks at the rim and
/// <see cref="Taper"/> more per block inward, so an island narrows to a keel instead of ending in a flat slab.</summary>
public sealed record UndersideSpec
{
    /// <summary>Blocks of rock under the top at the rim: a cell on the footprint's edge hangs this far.</summary>
    [JsonPropertyName("edge")]  public double Edge { get; init; } = 4;

    /// <summary>Blocks of extra depth per block inward from the rim.</summary>
    [JsonPropertyName("taper")] public double Taper { get; init; } = 0.9;

    /// <summary>The amplitude, in blocks, of the noise added to the depth; 0 leaves the underside smooth.</summary>
    [JsonPropertyName("rough")] public double Rough { get; init; }

    /// <summary>The noise row, so the underside is the same on every build.</summary>
    [JsonPropertyName("seed")]  public int Seed { get; init; }

    /// <summary>Ids of shapes on the layer whose outline beside open air is a sheer side: the cells nearest it
    /// hang 26 blocks and 1.2 more per block inward, a face that drops far before it narrows. Absent, no side
    /// is sheer.</summary>
    [JsonPropertyName("sheer")] public List<string>? Sheer { get; init; }
}
