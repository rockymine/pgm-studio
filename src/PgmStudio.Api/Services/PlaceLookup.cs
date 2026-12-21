using PgmStudio.Vocabulary;
using PgmStudio.Contracts;
using PgmStudio.Geom.Relief;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Api.Services;

/// <summary>
/// Which of a map's places a column of ground falls in: the ground its outline holds (<see cref="PlaceAreas"/>),
/// the last place listed first, as the canvas draws it on top. An area is in the place that holds the most of its
/// columns.
/// </summary>
public static class PlaceLookup
{
    /// <summary>The id of the place the column (<paramref name="x"/>, <paramref name="z"/>) falls in, or null.</summary>
    public static string? At(IReadOnlyList<Place> places, double x, double z) => At(Outlines(places), x, z);

    /// <summary>The id of the place holding the most of <paramref name="columns"/>, or null where none holds any.</summary>
    public static string? Of(IReadOnlyList<Place> places, IEnumerable<(double X, double Z)> columns)
    {
        var outlines = Outlines(places);
        return columns.Select(column => At(outlines, column.X, column.Z)).OfType<string>()
            .GroupBy(id => id).OrderByDescending(group => group.Count()).Select(group => group.Key).FirstOrDefault();
    }

    private static List<(string Id, MaskArea? Area)> Outlines(IReadOnlyList<Place> places) =>
        [.. places.Select(place => (place.Id, PlaceAreas.AreaOf(place.Shape, place.Points)))];

    private static string? At(List<(string Id, MaskArea? Area)> outlines, double x, double z)
    {
        for (var at = outlines.Count - 1; at >= 0; at--)
            if (outlines[at].Area is { } area && PlaceAreas.Holds(area, x + 0.5, z + 0.5)) return outlines[at].Id;
        return null;
    }
}
