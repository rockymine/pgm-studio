using System.Text.Json;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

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
        if (PlaceShapes.Points(shape) is not var (least, _) || points is null || points.Count < least
            || points.Any(point => point is not { Length: >= 2 })) return null;
        return OutlineReader.ShapeOf(OutlineOf(shape!, points)) is { } drawn ? MaskArea.Of(drawn) : null;
    }

    private static StatedOutline OutlineOf(string shape, IReadOnlyList<double[]> points)
    {
        if (shape == PlaceShapes.Point)
            return new() { Type = OutlineKinds.Ellipse, CenterX = points[0][0], CenterZ = points[0][1], Radius = Reach };
        if (shape != PlaceShapes.Rectangle) return new() { Type = shape, Vertices = [.. points], Radius = Reach };
        var box = Rectangle.Spanning(points[0][0], points[0][1], points[1][0], points[1][1]);
        return new() { Type = shape, MinX = box.MinX, MinZ = box.MinZ, MaxX = box.MaxX, MaxZ = box.MaxZ };
    }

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
