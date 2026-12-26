
namespace PgmStudio.Geom;

/// <summary>What a <see cref="Shape"/> is.</summary>
public enum ShapeKind
{
    /// <summary>One spot on the plan.</summary>
    Point,
    /// <summary>A centreline and a half-width.</summary>
    Line,
    /// <summary>The inside of a closed ring.</summary>
    Area,
    /// <summary>The surface drawn through lines with heights, each joined to the one before it.</summary>
    Loft,
    /// <summary>The surface over points with heights, joined into triangles.</summary>
    Mesh,
    /// <summary>A body standing in the block grid.</summary>
    Solid,
}

/// <summary>A plan shape as blocks see it: its outline ring, the columns whose centres it holds, and its body where it has one.</summary>
public sealed class Shape
{
    /// <summary>Points round an ellipse's outline.</summary>
    public const int EllipsePoints = 64;

    /// <summary>Points sampled on each curved edge of a polygon, its end excluded.</summary>
    public const int BezierSamples = 16;

    private static readonly IReadOnlyList<double[]> NoRing = [];

    private readonly IReadOnlyList<(double[]? In, double[]? Out)> _handles;
    private readonly LineWidths? _widths;
    private readonly LineEnds _ends;
    private readonly int _samples;
    private IReadOnlyList<double[]>? _outline;
    private double[]? _arcs;
    private (double At, double Height)[]? _heights;
    private List<(int A, int B, int C)>? _triangles;
    private Dictionary<Column, int>? _tops;

    private Shape(ShapeKind kind, IReadOnlyList<double[]> points, Solid? body = null, double halfWidth = 0, Geom.Ellipse? axes = null,
                  LineWidths? widths = null, LineEnds ends = LineEnds.Square,
                  IReadOnlyList<Shape>? lines = null, int samples = 0, IReadOnlyList<(double[]? In, double[]? Out)>? handles = null)
    {
        _handles = handles ?? [];
        Lines = lines ?? [];
        _samples = samples;
        _ends = ends;
        _widths = widths;
        Kind = kind;
        Points = points;
        Body = body;
        HalfWidth = halfWidth;
        Axes = axes;
    }

    /// <summary>What the shape is.</summary>
    public ShapeKind Kind { get; }

    /// <summary>The points it was drawn through, each <c>[x, z]</c> or, where it states a height, <c>[x, z, height]</c>.</summary>
    public IReadOnlyList<double[]> Points { get; }

    /// <summary>The lines a loft is drawn through, in order; empty for every other kind.</summary>
    public IReadOnlyList<Shape> Lines { get; }

    /// <summary>The closed ring the shape covers; empty for a point, a loft, a mesh and a shape with nothing inside.</summary>
    public IReadOnlyList<double[]> Outline => _outline ??= Kind switch
    {
        ShapeKind.Line => StrokeOutline.Ring(Points, HalfWidth, _widths, _ends),
        ShapeKind.Solid => Body!.IsEmpty ? NoRing : Ring(Body.PlanBounds()),
        ShapeKind.Area => Axes is { } axes ? EllipseRing(axes) : Points.Count >= 3 ? CornerRing() : NoRing,
        _ => NoRing,
    };

    /// <summary>How far a line reaches to each side of its centreline; 0 for every other kind.</summary>
    public double HalfWidth { get; }

    /// <summary>The centre, radii and turn of an ellipse; null for every other shape.</summary>
    public Geom.Ellipse? Axes { get; }

    /// <summary>The body of a solid; null for every other kind.</summary>
    public Solid? Body { get; }

    /// <summary>One spot.</summary>
    public static Shape Point(double x, double z) => new(ShapeKind.Point, [[x, z]]);

    /// <summary>The band <paramref name="halfWidth"/> to each side of a centreline of straight legs; a closed one has no ends.</summary>
    public static Shape Line(IReadOnlyList<double[]> centreline, double halfWidth, LineEnds ends = LineEnds.Square,
                             LineWidths? widths = null)
        => new(ShapeKind.Line, centreline, halfWidth: halfWidth, widths: widths ?? (ends == LineEnds.Tapered ? LineWidths.Tapered : null), ends: ends);

    /// <summary>The band <paramref name="halfWidth"/> to each side of the line through the centres of
    /// <paramref name="columns"/>.</summary>
    public static Shape Line(IReadOnlyList<Column> columns, double halfWidth)
        => Line([.. columns.Select(column => column.Centre)], halfWidth);

    /// <summary>The surface through lines in order, every point of theirs stating the course it stands at.</summary>
    public static Shape Loft(IReadOnlyList<Shape> lines, int samplesPerBlock = 3)
        => new(ShapeKind.Loft, [.. lines.SelectMany(line => line.Points)], lines: lines, samples: samplesPerBlock);

    /// <summary>The surface over points in any order, each with its height, joined by <see cref="Delaunay"/>.</summary>
    public static Shape Mesh(IReadOnlyList<double[]> points) => new(ShapeKind.Mesh, points);

    /// <summary>The inside of <paramref name="ring"/>, as given.</summary>
    public static Shape Area(IReadOnlyList<double[]> ring) => new(ShapeKind.Area, ring);

    /// <summary>The rectangle between two corners, its ring from the low corner round.</summary>
    public static Shape Rectangle(double minX, double minZ, double maxX, double maxZ)
        => Area(Ring(new(minX, minZ, maxX, maxZ)));

    private static IReadOnlyList<double[]> Ring(Rectangle box)
        => [[box.MinX, box.MinZ], [box.MaxX, box.MinZ], [box.MaxX, box.MaxZ], [box.MinX, box.MaxZ]];

    /// <summary>The ellipse about a centre, its x radius turned <paramref name="turnDegrees"/> from east toward south, its ring points on whole blocks.</summary>
    public static Shape Ellipse(double centreX, double centreZ, double radiusX, double radiusZ, double turnDegrees = 0)
        => new(ShapeKind.Area, [[centreX, centreZ]], axes: new Geom.Ellipse(centreX, centreZ, radiusX, radiusZ, turnDegrees));

    private static List<double[]> EllipseRing(Geom.Ellipse axes)
    {
        var (centreX, centreZ, radiusX, radiusZ, turnDegrees, _) = axes;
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
        => new(ShapeKind.Area, corners, handles: handles is null ? null : [.. Enumerable.Range(0, corners.Count).Select(handles)]);

    /// <summary>The shape after a turn about a centre, its heights kept; for a line of one width or an area.</summary>
    public Shape Turned(Turn turn, double centreX, double centreZ)
    {
        if (Kind is not (ShapeKind.Line or ShapeKind.Area) || _widths is not null)
            throw new InvalidOperationException("Only a line of one width or an area is turned.");
        double[] At(double[] point)
        {
            var (x, z) = turn.About(point[0], point[1], centreX, centreZ);
            return [x, z, .. point[2..]];
        }
        return new(Kind, [.. Points.Select(At)], halfWidth: HalfWidth, axes: Axes?.Turned(turn, centreX, centreZ), ends: _ends,
                   handles: [.. _handles.Select(handle => (handle.In is null ? null : At(handle.In), handle.Out is null ? null : At(handle.Out)))]);
    }

    /// <summary>An ellipse's centre, the middle of any other area, or the place half way along a line.</summary>
    public (double X, double Z) Centre => Kind switch
    {
        ShapeKind.Line => PointAlong(Arcs[^1] / 2),
        ShapeKind.Area => Axes is { } axes ? (axes.CentreX, axes.CentreZ) : PgmStudio.Geom.Polygon.Centroid(Outline),
        _ => throw new InvalidOperationException("Only a line or an area has a centre."),
    };

    /// <summary>The box round an area, or round a line's points and its half-width past them.</summary>
    public Geom.Rectangle Bounds => Kind switch
    {
        ShapeKind.Line => Around(Points).Grown(HalfWidth),
        ShapeKind.Area => Axes?.Bounds ?? Around(Outline),
        _ => throw new InvalidOperationException("Only a line or an area has bounds."),
    };

    private static Geom.Rectangle Around(IReadOnlyList<double[]> points) =>
        PgmStudio.Geom.Rectangle.Around(points.Select(point => (point[0], point[1])));

    private IReadOnlyList<double[]> CornerRing()
    {
        if (_handles.Count == 0) return Points.All(corner => corner.Length == 2) ? Points : [.. Points.Select(corner => corner[..2])];
        var ring = new List<double[]>();
        for (var at = 0; at < Points.Count; at++)
        {
            var next = (at + 1) % Points.Count;
            double[] from = Points[at], to = Points[next];
            var (leaving, arriving) = (_handles[at].Out, _handles[next].In);
            if (leaving is not null || arriving is not null) ring.AddRange(Bezier(from, leaving ?? from, arriving ?? to, to));
            else ring.Add(from[..2]);
        }
        return ring;
    }

    /// <summary>A solid body, its outline the plan box it fits in.</summary>
    public static Shape Of(Solid body) => new(ShapeKind.Solid, [], body);

    /// <summary>The columns the shape covers, each tested at its centre; a line's are its <see cref="Hits"/>.</summary>
    public IEnumerable<Column> Cells() => Kind switch
    {
        ShapeKind.Point => [((int)Math.Floor(Points[0][0]), (int)Math.Floor(Points[0][1]))],
        ShapeKind.Solid => SolidCells(),
        ShapeKind.Line => Hits().Select(hit => new Column(hit.X, hit.Z)),
        ShapeKind.Loft => Tops.Keys,
        ShapeKind.Mesh => Triangles.SelectMany(corners => Inside([Points[corners.A], Points[corners.B], Points[corners.C]])).Distinct(),
        _ => Inside(Outline),
    };

    /// <summary>A line's columns whose centre is within its half-width, past neither square end, in order along it.</summary>
    /// <param name="halfWidthAt">The half-width at a column, at most twice <see cref="HalfWidth"/>.</param>
    public IEnumerable<(int X, int Z, PolylineHit Hit)> Hits(Func<int, int, PolylineHit, double>? halfWidthAt = null)
    {
        if (Kind != ShapeKind.Line) throw new InvalidOperationException("Only a line has hits.");
        if (Points.Count < 2 || HalfWidth <= 0 || Polyline.Length(Points) <= 0) return [];
        var reach = HalfWidth * 2 + 2;
        var (minX, minZ, maxX, maxZ) = Around(Points);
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

    /// <summary>How far along a line each of its points lies, in blocks.</summary>
    public IReadOnlyList<double> Arcs => _arcs ??= Lengths();

    private double[] Lengths()
    {
        var arcs = new double[Points.Count];
        for (var at = 1; at < arcs.Length; at++)
            arcs[at] = arcs[at - 1] + double.Hypot(Points[at][0] - Points[at - 1][0], Points[at][1] - Points[at - 1][1]);
        return arcs;
    }

    /// <summary>The place <paramref name="arc"/> blocks along a line, held to its ends.</summary>
    public (double X, double Z) PointAlong(double arc)
    {
        var to = LegAt(arc);
        double[] before = Points[to - 1], after = Points[to];
        var span = Arcs[to] - Arcs[to - 1];
        var share = span > 0 ? Math.Clamp((arc - Arcs[to - 1]) / span, 0, 1) : 0;
        return (before[0] + (after[0] - before[0]) * share, before[1] + (after[1] - before[1]) * share);
    }

    /// <summary>The place <paramref name="arc"/> blocks along a line, held to its ends, with the way the leg it lies on runs.</summary>
    public LinePlace PlaceAlong(double arc)
    {
        var to = LegAt(arc);
        double alongX = Points[to][0] - Points[to - 1][0], alongZ = Points[to][1] - Points[to - 1][1];
        var length = double.Hypot(alongX, alongZ);
        var (x, z) = PointAlong(arc);
        return length > 0 ? new(x, z, alongX / length, alongZ / length) : new(x, z, 0, 0);
    }

    private int LegAt(double arc)
    {
        var to = 1;
        while (to < Points.Count - 1 && (Arcs[to] < arc || Arcs[to] == 0)) to++;
        while (to > 1 && Arcs[to] == Arcs[to - 1]) to--;
        return to;
    }

    /// <summary>The place <paramref name="aside"/> blocks to the left of a line, <paramref name="arc"/> blocks along it.</summary>
    /// <param name="arc">How many blocks along the line.</param>
    /// <param name="aside">How far beside it, negative to the right.</param>
    /// <param name="reach">How far before and behind the line's direction is read.</param>
    public (double X, double Z) PointBeside(double arc, double aside, double reach)
    {
        var (x, z) = PointAlong(arc);
        var ahead = PointAlong(Math.Min(arc + reach, Arcs[^1]));
        var behind = PointAlong(Math.Max(arc - reach, 0));
        double alongX = ahead.X - behind.X, alongZ = ahead.Z - behind.Z;
        var length = Math.Max(double.Hypot(alongX, alongZ), 1e-9);
        return (x - alongZ / length * aside, z + alongX / length * aside);
    }

    /// <summary>The height <paramref name="arc"/> blocks along a line, straight between stated points; null where none is stated.</summary>
    public double? HeightAlong(double arc)
    {
        _heights ??= [.. Points.Zip(Arcs).Where(point => point.First.Length > 2).Select(point => (point.Second, point.First[2]))];
        if (_heights.Length == 0) return null;
        if (arc <= _heights[0].At) return _heights[0].Height;
        if (arc >= _heights[^1].At) return _heights[^1].Height;
        int before = 0, after = _heights.Length - 1;
        while (after - before > 1)
        {
            var middle = (before + after) / 2;
            if (_heights[middle].At < arc) before = middle;
            else after = middle;
        }
        var ((from, low), (to, high)) = (_heights[before], _heights[after]);
        return low + (high - low) * ((arc - from) / (to - from));
    }

    /// <summary>The height at a place, from a line's nearest point or the surface there; null where none is stated.</summary>
    public double? HeightAt(double x, double z)
    {
        if (Kind == ShapeKind.Line) return HeightAlong(Polyline.Nearest(Points, x, z).Arc);
        if (Kind == ShapeKind.Loft) return Tops.TryGetValue(Column.Holding(x, z), out var top) ? top : null;
        return HasSurface ? Triangulation.Interpolate(Points, Triangles, x, z) : null;
    }

    /// <summary>A mesh's height at the centre of every column of <paramref name="grid"/>, row by row along x.</summary>
    public double[] Heights(ColumnRect grid) => Kind == ShapeKind.Mesh
        ? Triangulation.Raster(Points, Triangles, grid) : throw new InvalidOperationException("Only a mesh has a grid of heights.");

    private bool HasSurface => Kind is ShapeKind.Area or ShapeKind.Mesh && Points.Count > 0 && Points.All(corner => corner.Length > 2);

    private List<(int A, int B, int C)> Triangles
        => _triangles ??= Kind == ShapeKind.Mesh ? Delaunay.Triangulate(Points) : Triangulation.EarClip(Points);

    /// <summary>The line with the heights stated at distances along it, a point put in where none stands.</summary>
    public Shape Graded(IEnumerable<(double Arc, double Height)> stated)
    {
        if (_widths is not null) throw new InvalidOperationException("Only a line of one width is graded.");
        var graded = stated.DistinctBy(height => height.Arc).ToDictionary(height => height.Arc, height =>
        {
            var (x, z) = PointAlong(height.Arc);
            return new[] { x, z, height.Height };
        });
        foreach (var (point, arc) in Points.Zip(Arcs)) graded.TryAdd(arc, [point[0], point[1]]);
        return Line([.. graded.OrderBy(point => point.Key).Select(point => point.Value)], HalfWidth, _ends);
    }

    /// <summary>The highest course a loft's surface reaches in each column it covers.</summary>
    public IReadOnlyDictionary<Column, int> Tops
    {
        get
        {
            if (_tops is not null) return _tops;
            _tops = [];
            foreach (var (x, y, z) in Geom.Loft.Blocks(Lines, _samples))
                if (!_tops.TryGetValue((x, z), out var top) || y > top) _tops[(x, z)] = y;
            return _tops;
        }
    }

    /// <summary>The columns a line's centreline runs through, from its first end to its last.</summary>
    public IReadOnlyList<Column> Centreline() => Kind == ShapeKind.Line
        ? [.. Line(Points, 0.5).Cells()] : throw new InvalidOperationException("Only a line has a centreline.");

    // A centre on the band's edge is on the band, as PGM holds a point on a region's edge (RegionSpan).
    private const double EdgeTolerance = 1e-9;

    private PolylineHit? OnLine(double x, double z, Func<PolylineHit, double>? halfWidthAt)
    {
        var hit = Polyline.Locate(Points, x, z, out var pastEnd);
        if (pastEnd && _ends != LineEnds.Round) return null;
        var here = halfWidthAt?.Invoke(hit)
                   ?? HalfWidth * (_widths?.ShareAt(hit.Along * (Points.Count - 1), Points.Count, hit.Side) ?? 1);
        return hit.Distance <= here + EdgeTolerance ? hit : null;
    }

    /// <summary>Whether the point is on a line's band, inside an area's outline, or is the point itself.</summary>
    public bool Contains(double x, double z) => Kind switch
    {
        ShapeKind.Point => Math.Floor(x) == Math.Floor(Points[0][0]) && Math.Floor(z) == Math.Floor(Points[0][1]),
        ShapeKind.Loft => Tops.ContainsKey(Column.Holding(x, z)),
        ShapeKind.Mesh => Triangles.Any(corners => PgmStudio.Geom.Polygon.Contains([Points[corners.A], Points[corners.B], Points[corners.C]], x, z)),
        ShapeKind.Line => Points.Count >= 2 && HalfWidth > 0 && Polyline.Length(Points) > 0 && OnLine(x, z, null) is not null,
        _ => Outline.Count >= 3 && PgmStudio.Geom.Polygon.Contains(Outline, x, z),
    };

    /// <summary>The columns whose centre is inside <paramref name="ring"/>, x by x.</summary>
    public static IEnumerable<Column> Inside(IReadOnlyList<double[]> ring)
    {
        if (ring.Count < 3) yield break;
        var (minX, minZ, maxX, maxZ) = Around(ring);
        int x0 = (int)Math.Floor(minX), x1 = (int)Math.Ceiling(maxX) - 1;
        int z0 = (int)Math.Floor(minZ), z1 = (int)Math.Ceiling(maxZ) - 1;
        var inside = PgmStudio.Geom.Polygon.CentresInside([.. ring], x0, z0, x1, z1);
        var width = x1 - x0 + 1;
        for (var x = x0; x <= x1; x++)
            for (var z = z0; z <= z1; z++)
                if (inside[(z - z0) * width + (x - x0)]) yield return (x, z);
    }

    private IEnumerable<Column> SolidCells()
    {
        Column? last = null;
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
