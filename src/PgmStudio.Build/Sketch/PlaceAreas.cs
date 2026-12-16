using System.Text.Json;
using PgmStudio.Geom.Relief;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Sketch;

/// <summary>The ground a place holds as a mask: a rectangle's or polygon's area, a band or disc of <see cref="Reach"/> round a polyline or point.</summary>
public static class PlaceAreas
{
    /// <summary>How near a point or a polyline the ground it holds lies, in blocks.</summary>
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
            PlaceShapes.Point => MaskArea.Of(Shape.Circle(plane[0].X, plane[0].Z, Reach)),
            PlaceShapes.Rectangle => Box(PgmRectangle.Spanning(plane[0].X, plane[0].Z, plane[1].X, plane[1].Z)),
            PlaceShapes.Polygon => MaskArea.Of(Shape.Polygon(points!)),
            PlaceShapes.Polyline => MaskArea.Of(Shape.Line(points!, Reach)),
            _ => null,
        };
    }

    private static MaskArea Box(PgmRectangle box) =>
        MaskArea.Of(Shape.Rectangle(box.MinX, box.MinZ, box.MaxX, box.MaxZ));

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

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static IEnumerable<Place> Read(string? placesJson)
    {
        if (string.IsNullOrWhiteSpace(placesJson)) return [];
        try { return JsonSerializer.Deserialize<PlacesDocument>(placesJson, Json)?.Places?.OfType<Place>() ?? []; }
        catch (JsonException) { return []; }
    }
}
