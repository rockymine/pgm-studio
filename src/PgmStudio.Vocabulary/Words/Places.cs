using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>A map's places: what the map is for, drawn over its ground as named outlines that build nothing themselves.</summary>
/// <param name="Places">The places, in the order they are listed.</param>
/// <param name="Area">The ground the board should fill, <c>[minX, minZ, maxX, maxZ]</c>.</param>
/// <param name="Verdict">Where the places stand with the author, <c>proposed</c> where absent.</param>
public sealed record PlacesDocument(
    List<Place>? Places = null,
    double[]? Area = null,
    [property: WordSet(typeof(PlaceVerdicts))]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Verdict = null);

/// <summary>One place: a name, the outline it is drawn as, the play piece it holds, and what it is for.</summary>
/// <param name="Id">Its id, unique among the map's places.</param>
/// <param name="Name">What the list and the canvas label it.</param>
/// <param name="Outline">The outline, a point's or line's vertices with heights.</param>
/// <param name="Reach">Blocks round a point that are its ground, its one column where absent.</param>
/// <param name="Holds">The id of the play piece it holds, if any.</param>
/// <param name="Kind">What it is for, as <c>PlaceKinds.Outlines</c> allows.</param>
/// <param name="Floor">The block a rectangle, polygon or ellipse stands at.</param>
public sealed record Place(
    string Id,
    string Name,
    StatedOutline Outline,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Reach = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Holds = null,
    [property: WordSet(typeof(PlaceKinds))]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Kind = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Floor = null);
