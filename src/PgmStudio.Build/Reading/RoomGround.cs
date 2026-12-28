using System.Text.Json.Serialization;
using System.Text.Json;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>What a layout states about the ground under one play room, read as the same fields of a sketch shape.</summary>
public sealed class RoomGround
{
    /// <summary>Where the room's base sits, in blocks.</summary>
    [JsonPropertyName("floor")] public double? Floor { get; set; }

    /// <summary>The room's stated top, over <see cref="Floor"/>.</summary>
    [JsonPropertyName("height")] public double? Height { get; set; }

    /// <summary>A top per corner, interpolated across the region.</summary>
    [JsonPropertyName("anchor_heights")] public double[]? AnchorHeights { get; set; }

    /// <summary>Whether the modifiers leave the room's ground alone: <c>hold</c>, which a room's ground always is.</summary>
    [WordSet(typeof(ReliefScopes))]
    [JsonPropertyName("relief_scope")] public string? ReliefScope { get; set; }

    /// <summary>Whether the author corrected the room's height.</summary>
    [JsonPropertyName("height_authored")] public bool? HeightAuthored { get; set; }

    /// <summary>The sides whose ground the room is level with, as edge words.</summary>
    [WordSet(typeof(EdgeWords))]
    [JsonPropertyName("doors")] public string[]? Doors { get; set; }

    /// <summary>The theme the room's ground paints with, by id into the layout's registry.</summary>
    [JsonPropertyName("theme")] public string? Theme { get; set; }

    /// <summary>One material the room's ground is made of, in place of a theme.</summary>
    [JsonPropertyName("material")] public JsonElement? Material { get; set; }

    /// <summary>Whether the record states nothing.</summary>
    [JsonIgnore]
    public bool IsEmpty => Floor is null && Height is null && AnchorHeights is null && ReliefScope is null
                           && HeightAuthored is null && Doors is null && Theme is null && Material is null;
}
