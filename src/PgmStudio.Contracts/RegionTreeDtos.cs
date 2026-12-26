using System.Text.Json;
using System.Text.Json.Serialization;

namespace PgmStudio.Contracts;

/// <summary>
/// The map's regions as the editor reads them (<c>GET /map/{slug}/regions/tree</c>): the root regions
/// grouped by what they are for, each carrying the regions nested inside it, and the extent everything is
/// drawn against.
///
/// <para>This is the read every editor sidebar and the world canvas make on load, so its shape is what the
/// region UI is written against. A region that is named as another region's child is not a root and appears
/// only inside its parent, which is what makes this a tree rather than the flat registry
/// <c>GET /map/{slug}/regions</c> answers.</para>
/// </summary>
/// <param name="BoundingBox">The extent the canvas fits to — the stored surface box, or the detected
/// islands' AABB where no box was stored. Null on a map with neither.</param>
/// <param name="Groups">The root regions, one entry per category, in the order the editor offers them.</param>
public sealed record RegionTreeDto(
    IReadOnlyList<RegionGroupDto> Groups,
    [property: JsonPropertyName("bounding_box")] Bounds2dDto? BoundingBox);

/// <summary>One category of root regions, in the editor's order.</summary>
/// <param name="Name">The category key: <c>spawn</c>, <c>build</c>, `objective` or <c>other</c>.</param>
/// <param name="Label">What the group is called on screen.</param>
/// <param name="Regions">Its root regions, each with what is nested under it.</param>
public sealed record RegionGroupDto(string Name, string Label, IReadOnlyList<RegionNodeDto> Regions);

/// <summary>One region in the tree, with every region nested under it.</summary>
/// <param name="Id">The region's <c>map.xml</c> id; an inline region has none.</param>
/// <param name="Label">The id, <c>(type)</c> when anonymous, or <c>→ target</c> for a reference.</param>
/// <param name="Coords">Its <see cref="Type"/>'s numbers, such as <c>min_x</c> or <c>radius</c>.</param>
/// <param name="Polygon2d">The footprint as rings, for types with one and a known extent.</param>
/// <param name="Type">The region kind, such as <c>cuboid</c>, <c>circle</c> or <c>mirror</c>.</param>
/// <param name="Bounds">Its extent in plan, where it has one.</param>
/// <param name="IsNegative">Whether the region subtracts from a compound.</param>
/// <param name="SyntheticId">Whether the region is inline, with an empty <paramref name="Id"/>.</param>
/// <param name="Category">The region's own category; a nested build zone keeps its own.</param>
/// <param name="Subtype">Spawn: <c>point</c>/<c>protection</c>; wool: <c>room</c>/<c>monument</c>/<c>spawner</c>.</param>
/// <param name="Wiring">The spatial filter events applied here, such as <c>enter=only-blue</c>.</param>
/// <param name="Children">Every region nested under this one.</param>
/// <param name="Source">The region a <c>mirror</c> or <c>translate</c> derives from.</param>
public sealed record RegionNodeDto(
    string Id,
    string Type,
    string Label,
    RegionExtentDto? Bounds,
    IReadOnlyDictionary<string, JsonElement>? Coords,
    [property: JsonPropertyName("is_negative")] bool IsNegative,
    [property: JsonPropertyName("synthetic_id")] bool SyntheticId,
    string? Category,
    string? Subtype,
    IReadOnlyList<string>? Wiring,
    IReadOnlyList<RegionNodeDto> Children,
    RegionNodeDto? Source,
    [property: JsonPropertyName("polygon_2d")] RegionPolygonDto? Polygon2d = null);

/// <summary>
/// One region's extent in plan, which is <b>not</b> always four numbers: a half-space is unbounded on one
/// side and states that side as the string <c>oo</c> or <c>-oo</c>, exactly as the <c>map.xml</c> attribute
/// spells it. The values cross as they are written rather than being coerced, because a reader that clamps an
/// infinity has silently drawn a different region.
/// </summary>
/// <param name="MinX">The west edge: a number, or <c>-oo</c> where the region is unbounded that way.</param>
/// <param name="MinZ">The north edge, or <c>-oo</c>.</param>
/// <param name="MaxX">The east edge, or <c>oo</c>.</param>
/// <param name="MaxZ">The south edge, or <c>oo</c>.</param>
public sealed record RegionExtentDto(
    [property: JsonPropertyName("min_x")] JsonElement MinX,
    [property: JsonPropertyName("min_z")] JsonElement MinZ,
    [property: JsonPropertyName("max_x")] JsonElement MaxX,
    [property: JsonPropertyName("max_z")] JsonElement MaxZ);

/// <summary>
/// A region's footprint as rings of <c>[x, z]</c> pairs. <see cref="Polygons"/> is every part — a union of
/// disjoint shapes has several — and <see cref="Exterior"/> and <see cref="Holes"/> repeat the first part's
/// rings at the top level, for a reader that draws one outline and does not handle the multi-part case.
/// </summary>
/// <param name="Polygons">Every part of the footprint — a union of disjoint shapes has several.</param>
/// <param name="Exterior">The first part's outline, repeated here for a reader that draws one shape.</param>
/// <param name="Holes">The first part's holes, repeated for the same reason.</param>
public sealed record RegionPolygonDto(
    IReadOnlyList<RegionRingsDto> Polygons,
    IReadOnlyList<IReadOnlyList<double>> Exterior,
    IReadOnlyList<IReadOnlyList<IReadOnlyList<double>>> Holes);

/// <summary>One part of a footprint: its outline, and the rings cut out of it.</summary>
/// <param name="Exterior">The outline, as <c>[x, z]</c> pairs.</param>
/// <param name="Holes">The rings cut out of it, each a list of the same pairs.</param>
public sealed record RegionRingsDto(
    IReadOnlyList<IReadOnlyList<double>> Exterior,
    IReadOnlyList<IReadOnlyList<IReadOnlyList<double>>> Holes);
