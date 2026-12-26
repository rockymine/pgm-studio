using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>How far the rock under a floating layer hangs below its top: <see cref="Edge"/> blocks at the rim and
/// <see cref="Taper"/> more per block inward.</summary>
public sealed record UndersideSpec
{
    /// <summary>Blocks of rock under the top at the rim: a cell on the footprint's edge hangs this far.</summary>
    [JsonPropertyName("edge")]  public double Edge { get; init; } = 4;

    /// <summary>Blocks of extra depth per block inward from the rim.</summary>
    [JsonPropertyName("taper")] public double Taper { get; init; } = 0.9;

    /// <summary>How many blocks noise lowers or lifts the rock's floor; 0 leaves the underside smooth.</summary>
    [JsonPropertyName("undulation")] public double Undulation { get; init; }

    /// <summary>The noise row, so the underside is the same on every build.</summary>
    [JsonPropertyName("seed")]  public int Seed { get; init; }

    /// <summary>Ids of the layer's shapes that drop sheer beside open air: 26 blocks and 1.2 more per block inward.</summary>
    [JsonPropertyName("sheer")] public List<string>? Sheer { get; init; }
}
