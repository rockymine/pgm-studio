using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>How the edge of an outline wanders off the line it is drawn on.</summary>
public sealed class StatedRough
{
    /// <summary>The width in blocks of the widest bump.</summary>
    [JsonPropertyName("cell")] public double? Cell { get; set; }

    /// <summary>The most the edge moves in or out, a share of its distance from the middle, 0 to 0.5.</summary>
    [JsonPropertyName("share")] public double? Share { get; set; }

    /// <summary>What the bumps are drawn from; absent, 0.</summary>
    [JsonPropertyName("seed"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public uint? Seed { get; set; }
}
