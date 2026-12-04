using System.Text.Json;
using PgmStudio.Geom.Relief;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Sketch;

/// <summary>The ground a place of the map's places (<c>PUT /map/{slug}/places</c>) holds, as an outline in blocks:
/// a box or a ring is its area, a line the band within <see cref="Reach"/> of it and a point the disc of that
/// radius. A note's mark falls in the place whose outline holds it; a paint rule held to a place lays within its
/// width of that outline (<see cref="SketchRasterizer.NearCells"/>).</summary>
public static class PlaceAreas
{
    /// <summary>How near a point or a line the ground it holds lies, in blocks.</summary>
    public const double Reach = 2;

    /// <summary>The outline a place of <paramref name="shape"/> drawn through <paramref name="points"/>
    /// (<c>[x, z]</c> or <c>[x, z, y]</c>) holds; null for a shape that is none, too few points, or a coordinate
    /// that is not a finite number.</summary>
    public static MaskArea? AreaOf(string? shape, IReadOnlyList<double[]>? points)
    {
        var plane = new List<(double X, double Z)>();
        foreach (var point in points ?? [])
        {
            if (point is not { Length: >= 2 } || !double.IsFinite(point[0]) || !double.IsFinite(point[1])) return null;
            plane.Add((point[0], point[1]));
        }
        if (PlaceShapes.Points(shape) is not var (least, _) || plane.Count < least) return null;
        return shape switch
        {
            PlaceShapes.Point => MaskArea.Ellipse(plane[0].X, plane[0].Z, Reach, Reach),
            PlaceShapes.Box => MaskArea.Polygon(
                [(Math.Min(plane[0].X, plane[1].X), Math.Min(plane[0].Z, plane[1].Z)),
                 (Math.Max(plane[0].X, plane[1].X), Math.Min(plane[0].Z, plane[1].Z)),
                 (Math.Max(plane[0].X, plane[1].X), Math.Max(plane[0].Z, plane[1].Z)),
                 (Math.Min(plane[0].X, plane[1].X), Math.Max(plane[0].Z, plane[1].Z))]),
            PlaceShapes.Ring => MaskArea.Polygon(plane),
            PlaceShapes.Line => MaskArea.Line(plane, 2 * Reach),
            _ => null,
        };
    }

    /// <summary>Whether <paramref name="area"/> holds the block-space point (<paramref name="x"/>,
    /// <paramref name="z"/>): inside it, or on its rim.</summary>
    public static bool Holds(MaskArea area, double x, double z) => area.E(x, z) <= 1;

    /// <summary>Every place of <paramref name="placesJson"/> that draws, by id. Null or empty text, or text that does
    /// not read, has no places.</summary>
    public static IReadOnlyDictionary<string, MaskArea> Of(string? placesJson)
    {
        var areas = new Dictionary<string, MaskArea>(StringComparer.Ordinal);
        foreach (var place in Read(placesJson))
            if (place.Id is { } id && AreaOf(place.Shape, place.Points) is { } area) areas.TryAdd(id, area);
        return areas;
    }

    /// <summary>The ids <paramref name="placesJson"/> names, whether or not each draws.</summary>
    public static IReadOnlySet<string> Ids(string? placesJson) =>
        Read(placesJson).Select(place => place.Id).OfType<string>().ToHashSet(StringComparer.Ordinal);

    private sealed record Stated(string? Id, string? Shape, double[][]? Points);

    private sealed record StatedPlaces(List<Stated?>? Places);

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static IEnumerable<Stated> Read(string? placesJson)
    {
        if (string.IsNullOrWhiteSpace(placesJson)) return [];
        try { return JsonSerializer.Deserialize<StatedPlaces>(placesJson, Json)?.Places?.OfType<Stated>() ?? []; }
        catch (JsonException) { return []; }
    }
}
