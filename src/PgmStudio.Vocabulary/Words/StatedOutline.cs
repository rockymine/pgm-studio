using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>An outline as a document states it, for whatever is drawn with it.</summary>
public class StatedOutline
{
    /// <summary>What it is drawn as, a word of <see cref="OutlineKinds"/>.</summary>
    [JsonPropertyName("type")] public string Type { get; set; } = "";

    /// <summary>The points of a point, polygon or polyline, <c>[x, z]</c>, or <c>[x, z, y]</c> with a height.</summary>
    [JsonPropertyName("vertices")] public double[][]? Vertices { get; set; }

    /// <summary>The handles of a polygon's curved edges, by the index of the vertex.</summary>
    [JsonPropertyName("controls")] public Dictionary<string, OutlineControl>? Controls { get; set; }

    /// <summary>A rectangle's west edge.</summary>
    [JsonPropertyName("min_x")] public double? MinX { get; set; }

    /// <summary>A rectangle's north edge.</summary>
    [JsonPropertyName("min_z")] public double? MinZ { get; set; }

    /// <summary>A rectangle's east edge, one past its last block.</summary>
    [JsonPropertyName("max_x")] public double? MaxX { get; set; }

    /// <summary>A rectangle's south edge, one past its last block.</summary>
    [JsonPropertyName("max_z")] public double? MaxZ { get; set; }

    /// <summary>An ellipse's centre along x.</summary>
    [JsonPropertyName("center_x")] public double? CenterX { get; set; }

    /// <summary>An ellipse's centre along z.</summary>
    [JsonPropertyName("center_z")] public double? CenterZ { get; set; }

    /// <summary>An ellipse's radius along its own x, or a polyline's reach to each side, in blocks.</summary>
    [JsonPropertyName("radius")] public double? Radius { get; set; }

    /// <summary>An ellipse's radius along its own z; absent, <see cref="Radius"/> and the ellipse is a circle.</summary>
    [JsonPropertyName("radius_z")] public double? RadiusZ { get; set; }

    /// <summary>Degrees an ellipse is turned from east toward south.</summary>
    [JsonPropertyName("turn")] public double? Turn { get; set; }
}
