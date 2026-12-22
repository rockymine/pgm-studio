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
    private readonly StrokeEdge _edge;
    private readonly uint _seed;
    private readonly LineEnds _ends;
    private IReadOnlyList<double[]>? _outline;

    private Shape(ShapeKind kind, IReadOnlyList<double[]> points, Func<IReadOnlyList<double[]>> outline, Solid? body = null,
                  double halfWidth = 0, EllipseAxes? axes = null, StrokeEdge edge = StrokeEdge.Solid, uint seed = 0,
                  LineEnds ends = LineEnds.Square)
    {
        _ends = ends;
        _edge = edge;
        _seed = seed;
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

    /// <summary>The band <paramref name="halfWidth"/> to each side of a centreline of straight legs; a closed one has no ends.</summary>
    public static Shape Line(IReadOnlyList<double[]> centreline, double halfWidth, StrokeEdge edge = StrokeEdge.Solid, uint seed = 0,
                             LineEnds ends = LineEnds.Square)
        => new(ShapeKind.Line, centreline, () => StrokeOutline.Ring(centreline, halfWidth, edge, seed, ends), halfWidth: halfWidth,
               edge: edge, seed: seed, ends: ends);

    /// <summary>The band <paramref name="halfWidth"/> to each side of the line through the centres of
    /// <paramref name="columns"/>.</summary>
    public static Shape Line(IReadOnlyList<Column> columns, double halfWidth)
        => Line([.. columns.Select(column => column.Centre)], halfWidth);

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

    /// <summary>The columns the shape covers, each tested at its centre; a line's are its <see cref="Hits"/>.</summary>
    public IEnumerable<(int X, int Z)> Cells() => Kind switch
    {
        ShapeKind.Point => [((int)Math.Floor(Points[0][0]), (int)Math.Floor(Points[0][1]))],
        ShapeKind.Solid => SolidCells(),
        ShapeKind.Line => Hits().Select(hit => (hit.X, hit.Z)),
        _ => Inside(Outline),
    };

    /// <summary>A line's columns whose centre is within its half-width, past neither square end, in order along it.</summary>
    /// <param name="halfWidthAt">The half-width at a column, at most twice <see cref="HalfWidth"/>.</param>
    public IEnumerable<(int X, int Z, PolylineHit Hit)> Hits(Func<int, int, PolylineHit, double>? halfWidthAt = null)
    {
        if (Kind != ShapeKind.Line) throw new InvalidOperationException("Only a line has hits.");
        if (Points.Count < 2 || HalfWidth <= 0 || Polyline.Length(Points) <= 0) return [];
        var reach = HalfWidth * 2 + 2;
        var (minX, minZ, maxX, maxZ) = PgmStudio.Geom.Rectangle.Around(Points.Select(point => (point[0], point[1])));
        var found = new List<(int X, int Z, PolylineHit Hit)>();
        for (var z = (int)Math.Floor(minZ - reach); z <= (int)Math.Ceiling(maxZ + reach); z++)
        for (var x = (int)Math.Floor(minX - reach); x <= (int)Math.Ceiling(maxX + reach); x++)
        {
            var centre = new Column(x, z).Centre;
            if (OnLine(centre[0], centre[1], halfWidthAt is null ? null : hit => halfWidthAt(x, z, hit)) is { } hit)
                found.Add((x, z, hit));
        }
        return found.OrderBy(cell => cell.Hit.Arc).ThenBy(cell => cell.X).ThenBy(cell => cell.Z);
    }

    /// <summary>The columns a line's centreline runs through, from its first end to its last.</summary>
    public IReadOnlyList<(int X, int Z)> Centreline() => Kind == ShapeKind.Line
        ? [.. Line(Points, 0.5).Cells()] : throw new InvalidOperationException("Only a line has a centreline.");

    // A centre on the band's edge is on the band, as PGM holds a point on a region's edge (RegionSpan).
    private const double EdgeTolerance = 1e-9;

    private PolylineHit? OnLine(double x, double z, Func<PolylineHit, double>? halfWidthAt)
    {
        var hit = Polyline.Locate(Points, x, z, out var pastEnd);
        if (pastEnd && _ends == LineEnds.Square) return null;
        var here = halfWidthAt?.Invoke(hit)
                   ?? StrokeOutline.HalfWidth(HalfWidth, _edge, _seed, hit.Along * (Points.Count - 1), Points.Count, hit.Side);
        return hit.Distance <= here + EdgeTolerance ? hit : null;
    }

    /// <summary>Whether the point is on a line's band, inside an area's outline, or is the point itself.</summary>
    public bool Holds(double x, double z) => Kind switch
    {
        ShapeKind.Point => Math.Floor(x) == Math.Floor(Points[0][0]) && Math.Floor(z) == Math.Floor(Points[0][1]),
        ShapeKind.Line => Points.Count >= 2 && HalfWidth > 0 && Polyline.Length(Points) > 0 && OnLine(x, z, null) is not null,
        _ => Outline.Count >= 3 && PgmStudio.Geom.Polygon.PointInRing(x, z, Outline),
    };

    /// <summary>The columns whose centre is inside <paramref name="ring"/>, x by x.</summary>
    public static IEnumerable<(int X, int Z)> Inside(IReadOnlyList<double[]> ring)
    {
        if (ring.Count < 3) yield break;
        var (minX, minZ, maxX, maxZ) = PgmStudio.Geom.Rectangle.Around(ring.Select(point => (point[0], point[1])));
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
