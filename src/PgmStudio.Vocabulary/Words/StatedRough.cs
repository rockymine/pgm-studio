using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>How the edge of an outline wanders off the line it is drawn on.</summary>
public sealed class StatedRough
{
    /// <summary>The width in blocks of the widest bump.</summary>
    [JsonPropertyName("cell"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Cell { get; set; }

    /// <summary>How far the edge moves, 0 to 0.5; at 0.5 it reaches between two thirds and twice as far.</summary>
    [JsonPropertyName("share")] public double? Share { get; set; }

    /// <summary>What the bumps are drawn from; absent, 0.</summary>
    [JsonPropertyName("seed"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public uint? Seed { get; set; }
}
