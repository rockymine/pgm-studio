using System.Text.Json;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The ground a place holds as a mask: the inside of its outline, and round a point the disc of its reach.</summary>
public static class PlaceAreas
{
    /// <summary>The ground <paramref name="place"/> holds; null for an outline that draws nothing.</summary>
    public static MaskArea? AreaOf(Vocabulary.Place place) =>
        place.Outline is not { } outline || OutlineReader.ShapeOf(outline) is not { } drawn ? null
            : MaskArea.Of(drawn.Kind == ShapeKind.Point ? Round(drawn, place.Reach) : drawn);

    private static Shape Round(Shape point, double? reach)
    {
        if (reach is > 0 and var radius) return Shape.Circle(point.Points[0][0], point.Points[0][1], radius);
        var column = ColumnRect.Around(point.Cells());
        return Shape.Rectangle(column.MinX, column.MinZ, column.MaxX, column.MaxZ);
    }

    /// <summary>Every place of <paramref name="placesJson"/> that draws, by id. Null or empty text, or text that does
    /// not read, has no places.</summary>
    public static IReadOnlyDictionary<string, MaskArea> Of(string? placesJson)
    {
        var areas = new Dictionary<string, MaskArea>(StringComparer.Ordinal);
        foreach (var place in Read(placesJson))
            if (place.Id is { } id && AreaOf(place) is { } area) areas.TryAdd(id, area);
        return areas;
    }

    /// <summary>The ids <paramref name="placesJson"/> names, whether or not each draws.</summary>
    public static IReadOnlySet<string> Ids(string? placesJson) =>
        Read(placesJson).Select(place => place.Id).OfType<string>().ToHashSet(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static IEnumerable<Vocabulary.Place> Read(string? placesJson)
    {
        if (string.IsNullOrWhiteSpace(placesJson)) return [];
        try { return JsonSerializer.Deserialize<PlacesDocument>(placesJson, Json)?.Places?.OfType<Vocabulary.Place>() ?? []; }
        catch (JsonException) { return []; }
    }
}
