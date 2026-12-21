using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>A map's places, the document <c>GET</c> and <c>PUT /map/{slug}/places</c> answer and take: what the map
/// is for, drawn over its ground as named shapes. No ground is built from them until a place is taken over as a
/// shape of the sketch. Each write is a change in the map's history.</summary>
/// <param name="Places">The places, in the order they are listed.</param>
/// <param name="Area">The ground the board is meant to fill, <c>[minX, minZ, maxX, maxZ]</c> in blocks, where the
/// one drawing it states one; absent leaves the board the size of what is drawn.</param>
/// <param name="Verdict">Where the places stand with the map's author; absent is <c>proposed</c>. An agent builds
/// on places the author has <c>approved</c>.</param>
public sealed record PlacesDocument(
    List<Place>? Places = null,
    double[]? Area = null,
    [property: WordSet(typeof(PlaceVerdicts))]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Verdict = null);

/// <summary>One place: a name, the shape it is drawn as, the play piece it holds, and what it is for.</summary>
/// <param name="Id">Its id, unique among the map's places.</param>
/// <param name="Name">What the list and the canvas label it.</param>
/// <param name="Shape">What it is drawn as.</param>
/// <param name="Points">Its <c>[x, z]</c> points in blocks, a point's or polyline's with heights.</param>
/// <param name="Holds">The id of the play piece it holds, if any.</param>
/// <param name="Kind">What it is for, which <c>PlaceKinds.Shapes</c> ties to its shape.</param>
/// <param name="Floor">The block a rectangle or polygon stands at.</param>
public sealed record Place(
    string Id,
    string Name,
    [property: WordSet(typeof(PlaceShapes))] string Shape,
    double[][] Points,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Holds = null,
    [property: WordSet(typeof(PlaceKinds))]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Kind = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Floor = null);
