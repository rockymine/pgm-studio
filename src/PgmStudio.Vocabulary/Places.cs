using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>A map's places — the document <c>GET</c> and <c>PUT /map/{slug}/places</c> answer and take, and the
/// inputs a stepwise ground is built from: what the map is for, drawn over its ground as named shapes. A sketch
/// board builds no ground from them. Each write is a change in the map's history.</summary>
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
/// <param name="Id">Its id, unique among the map's places, which a note on it names.</param>
/// <param name="Name">What it is called, as the list and the canvas label it.</param>
/// <param name="Shape">What it is drawn as.</param>
/// <param name="Points">Its points, <c>[[x, z], …]</c> in blocks: one for a point, two corners for a box, three or
/// more for a ring and two or more for a line. A point's or a line's points may each carry its height as a third
/// coordinate, <c>[x, z, y]</c>, every point of a line or none.</param>
/// <param name="Holds">The id of the play piece it holds, as <c>GET /map/{slug}/intent/pieces</c> names it;
/// absent for a place holding none.</param>
/// <param name="Kind">What the place is for, the step of a stepwise ground that reads it: a line's <c>road</c>,
/// <c>crest</c> or <c>path</c>, a box's <c>room</c>, a box's or a ring's <c>flat</c>, <c>hall</c>, <c>lane</c> or
/// <c>stair</c>. Absent for a place that only marks.</param>
/// <param name="Floor">The height a box or a ring stands at, in blocks: a flat's level, a room's or a space's floor
/// block. Absent for a place stating none, and never on a point or a line, whose heights are their points'.</param>
public sealed record Place(
    string Id,
    string Name,
    [property: WordSet(typeof(PlaceShapes))] string Shape,
    double[][] Points,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Holds = null,
    [property: WordSet(typeof(PlaceKinds))]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Kind = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Floor = null);
