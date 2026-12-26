using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>Reads a stated outline as the shape it draws.</summary>
public static class OutlineReader
{
    private const int RoughOctaves = 3;

    /// <summary>The words for the ends of a line.</summary>
    internal static readonly IReadOnlyDictionary<string, LineEnds> LineEndsNamed =
        Enum.GetValues<LineEnds>().ToDictionary(ends => ends.ToString().ToLowerInvariant());

    /// <summary>How the polyline of an outline stops; square where it does not say.</summary>
    internal static LineEnds EndsOf(StatedOutline? outline) => LineEndsNamed.GetValueOrDefault(outline?.Ends ?? "");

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

    /// <summary>The band of a polyline <paramref name="outline"/>, its edge wandering where it states <c>rough</c>.</summary>
    /// <param name="outline">The outline the band is of.</param>
    /// <param name="points">The points it was drawn through.</param>
    internal static Shape BandOf(StatedOutline outline, IReadOnlyList<double[]> points)
    {
        var stop = EndsOf(outline);
        var widths = MovedBy(outline.Rough) is { } moved ? LineWidths.ByPlace((x, z) => 1 / moved(x, z), stop == LineEnds.Tapered) : null;
        return Shape.Line(Centreline.Of(points), outline.Radius ?? 0, stop, widths);
    }

    /// <summary>How far the edge of <paramref name="outline"/> lies from its middle: a line's radius, or how deep an area is.</summary>
    internal static double? HalfWidthOf(StatedOutline outline) => ShapeOf(outline) switch
    {
        { Kind: ShapeKind.Line } line => line.HalfWidth,
        { Kind: ShapeKind.Area } area => MaskArea.Deepest(area),
        _ => null,
    };

    /// <summary>What a place's distance from the middle is multiplied by to read a rough edge; null for a straight one.</summary>
    internal static Func<double, double, double>? MovedBy(StatedRough? rough)
    {
        if (rough is not { Share: > 0 and var share, Cell: { } cell }) return null;
        var (edge, seed) = (new Roughness(share, cell, RoughOctaves), unchecked((int)(rough.Seed ?? 0)));
        return (x, z) => edge.Moved(1, x, z, seed);
    }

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
