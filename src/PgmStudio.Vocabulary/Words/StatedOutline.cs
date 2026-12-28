using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>An outline as a document states it, for whatever is drawn with it.</summary>
public class StatedOutline
{
    /// <summary>What it is drawn as, a word of <see cref="OutlineKinds"/>.</summary>
    [WordSet(typeof(OutlineKinds)), JsonPropertyName("type")] public virtual string Type { get; set; } = "";

    /// <summary>A rectangle's west edge.</summary>
    [JsonPropertyName("min_x"), JsonPropertyOrder(-1)] public double? MinX { get; set; }

    /// <summary>A rectangle's north edge.</summary>
    [JsonPropertyName("min_z"), JsonPropertyOrder(-1)] public double? MinZ { get; set; }

    /// <summary>A rectangle's east edge, one past its last block.</summary>
    [JsonPropertyName("max_x"), JsonPropertyOrder(-1)] public double? MaxX { get; set; }

    /// <summary>A rectangle's south edge, one past its last block.</summary>
    [JsonPropertyName("max_z"), JsonPropertyOrder(-1)] public double? MaxZ { get; set; }

    /// <summary>An ellipse's centre along x.</summary>
    [JsonPropertyName("center_x"), JsonPropertyOrder(-1)] public double? CenterX { get; set; }

    /// <summary>An ellipse's centre along z.</summary>
    [JsonPropertyName("center_z"), JsonPropertyOrder(-1)] public double? CenterZ { get; set; }

    /// <summary>An ellipse's radius along its own x, or a polyline's reach to each side, in blocks.</summary>
    [JsonPropertyName("radius"), JsonPropertyOrder(-1)] public double? Radius { get; set; }

    /// <summary>An ellipse's radius along its own z; absent, <see cref="Radius"/> and the ellipse is a circle.</summary>
    [JsonPropertyName("radius_z"), JsonPropertyOrder(-1), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? RadiusZ { get; set; }

    /// <summary>The points of a point, polygon or polyline, <c>[x, z]</c>, or <c>[x, z, y]</c> with a height.</summary>
    [JsonPropertyName("vertices"), JsonPropertyOrder(-1)] public double[][]? Vertices { get; set; }

    /// <summary>The handles of a polygon's curved edges, by the index of the vertex.</summary>
    [JsonPropertyName("controls"), JsonPropertyOrder(-1)] public Dictionary<string, OutlineControl>? Controls { get; set; }

    /// <summary>Degrees an ellipse or a solid is turned from east toward south.</summary>
    [JsonPropertyName("turn")] public double? Turn { get; set; }

    /// <summary>How a <c>polyline</c> stops: <c>square</c> where absent, <c>round</c>, or <c>tapered</c>, narrow at both ends.</summary>
    [WordSet(typeof(LineEndWords))]
    [JsonPropertyName("ends"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Ends { get; set; }

    /// <summary>How the edge of a ground or paint <c>polyline</c> wanders; absent, it is even.</summary>
    [JsonPropertyName("rough"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public StatedRough? Rough { get; set; }
}
