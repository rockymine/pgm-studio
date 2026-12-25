using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>Reads a stated outline as the shape it draws.</summary>
public static class OutlineReader
{
    /// <summary>The shape <paramref name="outline"/> draws, a polyline along straight legs; null where a field it reads is missing.</summary>
    public static Shape? ShapeOf(StatedOutline outline) => outline.Type switch
    {
        OutlineKinds.Point => PointsOf(outline, least: 1) is [var spot, ..] ? Shape.Point(spot[0], spot[1]) : null,
        OutlineKinds.Rectangle => Finite(outline.MinX, outline.MinZ, outline.MaxX, outline.MaxZ) is [var minX, var minZ, var maxX, var maxZ]
            ? Shape.Rectangle(minX, minZ, maxX, maxZ) : null,
        OutlineKinds.Polygon => PointsOf(outline, least: 3) is { } corners ? Shape.Polygon(corners, HandlesOf(outline.Controls)) : null,
        OutlineKinds.Ellipse => Finite(outline.CenterX, outline.CenterZ, outline.Radius, outline.RadiusZ ?? outline.Radius, outline.Turn ?? 0)
            is [var centreX, var centreZ, > 0 and var radiusX, > 0 and var radiusZ, var turn]
            ? Shape.Ellipse(centreX, centreZ, radiusX, radiusZ, turn) : null,
        OutlineKinds.Polyline => PointsOf(outline, least: 2) is { } line && Finite(outline.Radius) is [> 0 and var radius]
            ? Shape.Line(line, radius) : null,
        _ => null,
    };

    private static double[]? Finite(params double?[] stated) =>
        stated.All(number => number is { } value && double.IsFinite(value)) ? [.. stated.Select(number => number!.Value)] : null;

    private static double[][]? PointsOf(StatedOutline outline, int least) =>
        outline.Vertices is { } points && points.Length >= least
            && points.All(point => point is { Length: >= 2 } && point.All(double.IsFinite)) ? points : null;

    private static Func<int, (double[]? In, double[]? Out)>? HandlesOf(Dictionary<string, OutlineControl>? controls) =>
        controls is null || controls.Count == 0 ? null
            : at => controls.GetValueOrDefault(at.ToString()) is { } control ? (Paired(control.In), Paired(control.Out)) : (null, null);

    private static double[]? Paired(double[]? handle) => handle is { Length: >= 2 } ? handle : null;
}
