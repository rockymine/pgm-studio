using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Geom;

/// <summary>What a <see cref="Shape"/> is: a point, a line with a width, an area inside a ring, or a solid body.</summary>
public enum ShapeKind
{
    /// <summary>One spot on the plan.</summary>
    Point,
    /// <summary>A centreline and a half-width.</summary>
    Line,
    /// <summary>The inside of a closed ring.</summary>
    Area,
    /// <summary>A body standing in the block grid.</summary>
    Solid,
}

/// <summary>An ellipse's centre, its two radii and the turn of its x radius from east toward south, in degrees.</summary>
public readonly record struct EllipseAxes(double CentreX, double CentreZ, double RadiusX, double RadiusZ, double TurnDegrees);

/// <summary>A plan shape as blocks see it: its outline ring, the columns whose centres it holds, and its body where it has one.</summary>
public sealed class Shape
{
    /// <summary>Points round an ellipse's outline.</summary>
    public const int EllipsePoints = 64;

    /// <summary>Points sampled on each curved edge of a polygon, its end excluded.</summary>
    public const int BezierSamples = 16;

    private static readonly IReadOnlyList<double[]> NoRing = [];

    private readonly Func<IReadOnlyList<double[]>> _drawOutline;
    private IReadOnlyList<double[]>? _outline;

    private Shape(ShapeKind kind, IReadOnlyList<double[]> points, Func<IReadOnlyList<double[]>> outline, Solid? body = null,
                  double halfWidth = 0, EllipseAxes? axes = null)
    {
        Kind = kind;
        Points = points;
        _drawOutline = outline;
        Body = body;
        HalfWidth = halfWidth;
        Axes = axes;
    }

    /// <summary>What the shape is.</summary>
    public ShapeKind Kind { get; }

    /// <summary>The points it was drawn through: a point's one, a line's centreline, an area's corners, an ellipse's centre.</summary>
    public IReadOnlyList<double[]> Points { get; }

    /// <summary>The closed ring the shape covers; empty for a point and for a shape with nothing inside.</summary>
    public IReadOnlyList<double[]> Outline => _outline ??= _drawOutline();

    /// <summary>How far a line reaches to each side of its centreline; 0 for every other kind.</summary>
    public double HalfWidth { get; }

    /// <summary>The centre, radii and turn of an ellipse; null for every other shape.</summary>
    public EllipseAxes? Axes { get; }

    /// <summary>The body of a solid; null for every other kind.</summary>
    public Solid? Body { get; }

    /// <summary>One spot.</summary>
    public static Shape Point(double x, double z) => new(ShapeKind.Point, [[x, z]], () => NoRing);

    /// <summary>The band <paramref name="halfWidth"/> to each side of a centreline, its two edges drawn as <paramref name="edge"/>.</summary>
    public static Shape Line(IReadOnlyList<double[]> centreline, double halfWidth, StrokeEdge edge = StrokeEdge.Solid, uint seed = 0)
        => new(ShapeKind.Line, centreline, () => StrokeOutline.Ring(centreline, halfWidth, edge, seed), halfWidth: halfWidth);

    /// <summary>The inside of <paramref name="ring"/>, as given.</summary>
    public static Shape Area(IReadOnlyList<double[]> ring) => new(ShapeKind.Area, ring, () => ring.Count >= 3 ? ring : NoRing);

    /// <summary>The rectangle between two corners, its ring from the low corner round.</summary>
    public static Shape Rectangle(double minX, double minZ, double maxX, double maxZ)
        => Area([[minX, minZ], [maxX, minZ], [maxX, maxZ], [minX, maxZ]]);

    /// <summary>The ellipse about a centre, its x radius turned <paramref name="turnDegrees"/> from east toward south, its ring points on whole blocks.</summary>
    public static Shape Ellipse(double centreX, double centreZ, double radiusX, double radiusZ, double turnDegrees = 0)
        => new(ShapeKind.Area, [[centreX, centreZ]], () => EllipseRing(centreX, centreZ, radiusX, radiusZ, turnDegrees),
               axes: new EllipseAxes(centreX, centreZ, radiusX, radiusZ, turnDegrees));

    private static List<double[]> EllipseRing(double centreX, double centreZ, double radiusX, double radiusZ, double turnDegrees)
    {
        double turn = turnDegrees * Math.PI / 180, cosTurn = Math.Cos(turn), sinTurn = Math.Sin(turn);
        var ring = new List<double[]>(EllipsePoints);
        for (var at = 0; at < EllipsePoints; at++)
        {
            var angle = 2 * Math.PI * at / EllipsePoints;
            double alongX = radiusX * Math.Cos(angle), alongZ = radiusZ * Math.Sin(angle);
            ring.Add([Math.Round(centreX + alongX * cosTurn - alongZ * sinTurn),
                      Math.Round(centreZ + alongX * sinTurn + alongZ * cosTurn)]);
        }
        return ring;
    }

    /// <summary>The circle about a centre: an ellipse whose radii agree.</summary>
    public static Shape Circle(double centreX, double centreZ, double radius) => Ellipse(centreX, centreZ, radius, radius);

    /// <summary>The polygon through <paramref name="corners"/>, each edge curved where <paramref name="handles"/> gives it a handle.</summary>
    public static Shape Polygon(IReadOnlyList<double[]> corners, Func<int, (double[]? In, double[]? Out)>? handles = null)
    {
        if (corners.Count < 3) return new(ShapeKind.Area, corners, () => NoRing);
        if (handles is null) return new(ShapeKind.Area, corners, () => [.. corners.Select(corner => new[] { corner[0], corner[1] })]);
        var ring = new List<double[]>();
        for (var at = 0; at < corners.Count; at++)
        {
            var next = (at + 1) % corners.Count;
            double[] from = corners[at], to = corners[next];
            var leaving = handles(at).Out;
            var arriving = handles(next).In;
            if (leaving is not null || arriving is not null) ring.AddRange(Bezier(from, leaving ?? from, arriving ?? to, to));
            else ring.Add([from[0], from[1]]);
        }
        return new(ShapeKind.Area, corners, () => ring);
    }

    /// <summary>A solid body, its outline the plan box it fits in.</summary>
    public static Shape Of(Solid body)
    {
        if (body.IsEmpty) return new(ShapeKind.Solid, [], () => NoRing, body);
        var (minX, minZ, maxX, maxZ) = body.PlanBounds();
        return new(ShapeKind.Solid, [], () => [[minX, minZ], [maxX, minZ], [maxX, maxZ], [minX, maxZ]], body);
    }

    /// <summary>The columns the shape covers: a solid's, those whose centre is inside the outline, or a point's one.</summary>
    public IEnumerable<(int X, int Z)> Cells() => Kind switch
    {
        ShapeKind.Point => [((int)Math.Floor(Points[0][0]), (int)Math.Floor(Points[0][1]))],
        ShapeKind.Solid => SolidCells(),
        _ => Inside(Outline),
    };

    /// <summary>Whether the point is inside the outline, or is the point itself.</summary>
    public bool Holds(double x, double z) => Kind == ShapeKind.Point
        ? Math.Floor(x) == Math.Floor(Points[0][0]) && Math.Floor(z) == Math.Floor(Points[0][1])
        : Outline.Count >= 3 && PgmStudio.Geom.Polygon.PointInRing(x, z, Outline);

    /// <summary>The columns whose centre is inside <paramref name="ring"/>, x by x.</summary>
    public static IEnumerable<(int X, int Z)> Inside(IReadOnlyList<double[]> ring)
    {
        if (ring.Count < 3) yield break;
        var (minX, minZ, maxX, maxZ) = PgmRectangle.Around(ring.Select(point => (point[0], point[1])));
        int x0 = (int)Math.Floor(minX), x1 = (int)Math.Ceiling(maxX) - 1;
        int z0 = (int)Math.Floor(minZ), z1 = (int)Math.Ceiling(maxZ) - 1;
        var inside = PgmStudio.Geom.Polygon.CentresInside([.. ring], x0, z0, x1, z1);
        var width = x1 - x0 + 1;
        for (var x = x0; x <= x1; x++)
            for (var z = z0; z <= z1; z++)
                if (inside[(z - z0) * width + (x - x0)]) yield return (x, z);
    }

    private IEnumerable<(int X, int Z)> SolidCells()
    {
        (int X, int Z)? last = null;
        foreach (var run in Body!.Columns())
        {
            if (last == (run.X, run.Z)) continue;
            last = (run.X, run.Z);
            yield return (run.X, run.Z);
        }
    }

    private static IEnumerable<double[]> Bezier(double[] from, double[] leaving, double[] arriving, double[] to)
    {
        for (var step = 0; step < BezierSamples; step++)
        {
            double t = (double)step / BezierSamples, u = 1 - t;
            yield return [
                u * u * u * from[0] + 3 * u * u * t * leaving[0] + 3 * u * t * t * arriving[0] + t * t * t * to[0],
                u * u * u * from[1] + 3 * u * u * t * leaving[1] + 3 * u * t * t * arriving[1] + t * t * t * to[1],
            ];
        }
    }
}
