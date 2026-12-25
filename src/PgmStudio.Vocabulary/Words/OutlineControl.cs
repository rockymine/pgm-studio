using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>Bézier control points for a polygon edge (the segment leaving / arriving at a vertex).</summary>
public sealed class OutlineControl
{
    /// <summary>The handle on the segment arriving at the vertex, as an <c>[x, z]</c> offset from it.</summary>
    [JsonPropertyName("in")]  public double[]? In { get; set; }

    /// <summary>The handle on the segment leaving it.</summary>
    [JsonPropertyName("out")] public double[]? Out { get; set; }
}
