using PgmStudio.Geom;

namespace PgmStudio.Build.Reading;

/// <summary>
/// One outline of a modifier's mask, measured as <see cref="E"/>: 0 at its middle or deepest point, 1 on its rim
/// and over 1 outside it. An ellipse measures in its own radii; a polygon measures its distance to the outline
/// in units of its deepest interior point, so a thin sliver and a broad pond both run from 0 to 1. A line measures
/// its distance to the polyline in units of half its width, so <see cref="E"/> is 1 on the edge of the strip it
/// draws.
/// </summary>
public sealed class MaskArea
{
    private const double SameTolerance = 1e-6;
    private static readonly Vec3[] Reads = [new(1, 0, 0), new(0, 0, 1), new(1, 0, 1)];

    private readonly Ellipse _axes;
    private readonly (double X, double Z)[] _points = [];
    private readonly IReadOnlyList<double[]> _ring = [];
    private readonly bool _flipped;
    private Turn _turn;
    private Fold _folded = Fold.None;
    private double _aboutX, _aboutZ;

    private enum Field { Ellipse, Polygon, Board, Line }

    private readonly Field _field;

    /// <summary>What the mask is drawn as: a line, or an area (the board is the area of all the ground).</summary>
    public ShapeKind Kind => _field == Field.Line ? ShapeKind.Line : ShapeKind.Area;

    /// <summary>Whether the mask is all the ground there is.</summary>
    public bool IsBoard => _field == Field.Board;

    /// <summary>The outline as the author drew it: this one, or the area this one is an image of.</summary>
    public MaskArea Drawn { get; private set; }

    /// <summary>The line of a line mask, with the heights its points state; null for any other outline.</summary>
    public Shape? Line { get; }

    /// <summary>How many blocks one unit of <see cref="E"/> spans, for an operation that measures in blocks: the
    /// longer radius of an ellipse, the deepest interior distance of a polygon (at least one), half the width of a
    /// line, one for a board.</summary>
    public double Scale { get; }

    /// <summary>Whether an image of this line runs back along it (<see cref="Fold.RunsBack"/>).</summary>
    public bool RunsBothWays { get; private init; }

    private MaskArea(Field field, double scale) { _field = field; Scale = scale; Drawn = this; }

    private MaskArea(Ellipse axes)
    {
        _field = Field.Ellipse;
        Drawn = this;
        _axes = axes;
        Scale = Math.Max(axes.RadiusX, axes.RadiusZ);
    }

    private MaskArea((double X, double Z)[] points, double? scale = null)
    {
        _field = Field.Polygon;
        Drawn = this;
        _points = points;
        _ring = [.. points.Append(points[0]).Select(point => new[] { point.X, point.Z })];
        Scale = scale ?? RegionSpan.Cells(Rectangle.Around(points)).Select(column => column.Centre)
            .Where(centre => Polygon.PointInRing(centre[0], centre[1], _ring)).Select(centre => Polyline.Nearest(_ring, centre[0], centre[1]).Distance)
            .Append(1).Max();
    }

    private MaskArea(Shape line, bool flipped)
    {
        _field = Field.Line;
        Drawn = this;
        Line = line;
        _points = [.. line.Points.Select(point => (point[0], point[1]))];
        _flipped = flipped;
        Scale = line.HalfWidth;
    }

    /// <summary>All the ground there is, at full strength everywhere.</summary>
    public static MaskArea Board { get; } = new(Field.Board, 1);

    /// <summary>The mask of a shape: an ellipse measured in radii, a line from its centreline, an area from its rim.</summary>
    public static MaskArea Of(Shape shape) => shape switch
    {
        { Kind: ShapeKind.Line } => LineOf(shape),
        { Kind: ShapeKind.Area, Axes: { } axes } => axes is { RadiusX: > 0, RadiusZ: > 0 } ? new MaskArea(axes)
            : throw new ArgumentOutOfRangeException(nameof(shape), "An ellipse needs positive radii."),
        { Kind: ShapeKind.Area } => PolygonOf(shape.Outline.Select(point => (point[0], point[1]))),
        _ => throw new ArgumentException("A mask is a line or an area.", nameof(shape)),
    };

    private static MaskArea PolygonOf(IEnumerable<(double X, double Z)> points)
    {
        var outline = points.ToArray();
        if (outline.Length < 3) throw new ArgumentException("A polygon needs three points.", nameof(points));
        return new MaskArea(outline);
    }

    private static MaskArea LineOf(Shape line)
    {
        if (line.Points.Count < 2) throw new ArgumentException("A line needs two points.", nameof(line));
        if (!(line.HalfWidth > 0)) throw new ArgumentOutOfRangeException(nameof(line), "A line needs a positive width.");
        return new MaskArea(line, false);
    }

    /// <summary>The points of a line or a polygon, in the order they were drawn; empty for any other outline.</summary>
    public IReadOnlyList<(double X, double Z)> Points => _field is Field.Line or Field.Polygon ? _points : [];

    /// <summary>A line's length in blocks, 0 for any other outline.</summary>
    public double Length => Line?.Arcs[^1] ?? 0;

    /// <summary>The middle of the outline: an ellipse's centre, a polygon's centroid, the midpoint of a line's
    /// length; the origin for a board.</summary>
    public (double X, double Z) Centre
    {
        get
        {
            switch (_field)
            {
                case Field.Ellipse:
                    return (_axes.CentreX, _axes.CentreZ);
                case Field.Polygon:
                    double twiceArea = 0, sumX = 0, sumZ = 0;
                    for (int i = 0, j = _points.Length - 1; i < _points.Length; j = i++)
                    {
                        var cross = _points[j].X * _points[i].Z - _points[i].X * _points[j].Z;
                        twiceArea += cross;
                        sumX += (_points[j].X + _points[i].X) * cross;
                        sumZ += (_points[j].Z + _points[i].Z) * cross;
                    }
                    return Math.Abs(twiceArea) < 1e-9
                        ? (_points.Average(p => p.X), _points.Average(p => p.Z))
                        : (sumX / (3 * twiceArea), sumZ / (3 * twiceArea));
                case Field.Line:
                    return Line!.PointAlong(Length / 2);
                default:
                    return (0, 0);
            }
        }
    }

    /// <summary>Where a point stands against a line mask, its hand as the image runs; only a line answers.</summary>
    public PolylineHit Fix(double x, double z)
    {
        if (_field != Field.Line) throw new InvalidOperationException("Only a line has a side and a run.");
        var hit = Polyline.Nearest(Line!.Points, x, z);
        return _flipped ? hit with { Side = -hit.Side } : hit;
    }

    /// <summary>A line as a Catmull-Rom curve through its points, sampled about every
    /// <paramref name="step"/> blocks; any other outline is returned as it is.</summary>
    public MaskArea Smoothed(double step)
    {
        if (_field != Field.Line || _points.Length < 3) return this;
        var padded = new List<(double X, double Z)> { _points[0] };
        padded.AddRange(_points);
        padded.Add(_points[^1]);
        var curve = new List<double[]>();
        for (var i = 1; i < padded.Count - 2; i++)
        {
            var (p0, p1, p2, p3) = (padded[i - 1], padded[i], padded[i + 1], padded[i + 2]);
            var samples = Math.Max(2, (int)(Polyline.Length([[p1.X, p1.Z], [p2.X, p2.Z]]) / step));
            for (var k = 0; k < samples; k++)
            {
                double t = (double)k / samples, t2 = t * t, t3 = t2 * t;
                double Spline(double a, double b, double c, double d) =>
                    0.5 * (2 * b + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (-a + 3 * b - 3 * c + d) * t3);
                curve.Add([Spline(p0.X, p1.X, p2.X, p3.X), Spline(p0.Z, p1.Z, p2.Z, p3.Z)]);
            }
        }
        curve.Add([_points[^1].X, _points[^1].Z]);
        var smoothed = new MaskArea(Shape.Line(curve, Scale), _flipped) { RunsBothWays = RunsBothWays };
        return _turn == Turn.None ? smoothed : smoothed.ImageOf(Drawn, _turn, _aboutX, _aboutZ);
    }

    /// <summary>How far out the point lies: 0 at the middle, 1 on the rim, over 1 outside.</summary>
    public double E(double x, double z)
    {
        switch (_field)
        {
            case Field.Line:
                return Fix(x, z).Distance / Scale;
            case Field.Ellipse:
                return _axes.Out(x, z);
            case Field.Polygon:
                var edge = Polyline.Nearest(_ring, x, z).Distance / Scale;
                return Polygon.PointInRing(x, z, _ring) ? Math.Max(0, 1 - edge) : 1 + edge;
            default:
                return 0;
        }
    }

    /// <summary>Whether the area holds the point, its rim counted where <paramref name="edge"/> is true.</summary>
    public bool Holds(double x, double z, bool edge = true) => Holds(x, z, _field == Field.Ellipse ? 0 : E(x, z), edge);

    private bool Holds(double x, double z, double e, bool edge) =>
        _field == Field.Ellipse ? (_axes with { Edge = edge }).Holds(x, z) : edge ? e <= 1 : e < 1;

    /// <summary>This area after a turn about a centre, its distances measured from the image's own middle.</summary>
    public MaskArea Image(Turn turn, double centreX, double centreZ) =>
        _field == Field.Board ? this : Imaged(turn, centreX, centreZ).ImageOf(this, turn, centreX, centreZ);

    private MaskArea Imaged(Turn turn, double centreX, double centreZ)
    {
        switch (_field)
        {
            case Field.Ellipse:
                return new MaskArea(_axes.Turned(turn, centreX, centreZ));
            case Field.Polygon:
                return new MaskArea([.. _points.Select(p => turn.About(p.X, p.Z, centreX, centreZ))], Scale);
            case Field.Line:
                double[] Imaged(double[] point)
                {
                    var (x, z) = turn.About(point[0], point[1], centreX, centreZ);
                    return [x, z, .. point[2..]];
                }
                return new MaskArea(Shape.Line([.. Line!.Points.Select(Imaged)], Scale), _flipped ^ turn.Reflects());
            default:
                return this;
        }
    }

    private MaskArea ImageOf(MaskArea drawn, Turn turn, double centreX, double centreZ)
    {
        (Drawn, _turn, _aboutX, _aboutZ) = (drawn, turn, centreX, centreZ);
        return this;
    }

    /// <summary>The point of <see cref="Drawn"/> a point is the image of, and the turn that carries it back.</summary>
    public (double X, double Z, Turn Turn) ToDrawn(double x, double z)
    {
        if (_turn != Turn.None)
        {
            var (drawnX, drawnZ) = _turn.Inverse().About(x, z, _aboutX, _aboutZ);
            return (drawnX, drawnZ, _turn);
        }
        if (_folded.Order == 1) return (x, z, Turn.None);
        var stands = _folded.Canonical(x, z);
        if (Fold.SamePlace((x, z), stands)) return (x, z, Turn.None);
        foreach (var turn in _folded.Mode.Turns())
            if (turn.About(x, z, _aboutX, _aboutZ) is var image && Fold.SamePlace(image, stands)) return (image.X, image.Z, turn.Inverse());
        throw new InvalidOperationException("An image of the point stands for it.");
    }

    /// <summary>Where a point of <see cref="Drawn"/> stands here.</summary>
    public (double X, double Z) FromDrawn(double x, double z, Turn turn) => turn.About(x, z, _aboutX, _aboutZ);

    private static MaskArea FoldedBoard(Fold fold) =>
        new(Field.Board, 1) { _folded = fold, _aboutX = fold.CenterX, _aboutZ = fold.CenterZ };

    /// <summary>The bounds of the outline in blocks, a line's and an ellipse's widened by its scale; null for a board.</summary>
    public Rectangle? Bounds => _field switch
    {
        Field.Ellipse => new Rectangle(_axes.CentreX, _axes.CentreZ, _axes.CentreX, _axes.CentreZ).Grown(Scale),
        Field.Polygon => Rectangle.Around(_points),
        Field.Line => Rectangle.Around(_points).Grown(Scale),
        _ => null,
    };

    /// <summary>The columns whose centre lies inside the outline, x by x, with <see cref="E"/> there; none for a board.</summary>
    public IEnumerable<(Column Column, double E)> Cells()
    {
        if (Bounds is not { } bounds) yield break;
        foreach (var column in RegionSpan.Cells(bounds))
            if (column.Centre is var centre && E(centre[0], centre[1]) is var e && Holds(centre[0], centre[1], e, edge: false)) yield return (column, e);
    }

    /// <summary>The areas and each of their images under <paramref name="fold"/>, in order, no outline twice.</summary>
    public static List<MaskArea> Fanned(IEnumerable<MaskArea> areas, Fold fold)
    {
        var fanned = new List<MaskArea>();
        foreach (var area in areas)
        {
            if (area.IsBoard)
            {
                if (!fanned.Any(area.SameOutline)) fanned.Add(fold.Order > 1 ? FoldedBoard(fold) : area);
                continue;
            }
            var bothWays = area.Line is { } line && fold.RunsBack(line.Points);
            var drawn = bothWays ? area.BothWays() : area;
            if (!fanned.Any(drawn.SameOutline)) fanned.Add(drawn);
            foreach (var turn in fold.Mode.Turns())
            {
                var image = area.Image(turn, fold.CenterX, fold.CenterZ);
                if (bothWays) image = image.BothWays();
                if (!fanned.Any(image.SameOutline)) fanned.Add(image);
            }
        }
        return fanned;
    }

    /// <summary>The images of <paramref name="fold"/> this area stands on, the drawn one first and no outline twice.</summary>
    public IReadOnlyList<int> OwnImages(Fold fold) =>
        IsBoard ? [0] : [.. Fanned([this], fold).Select(area => fold.Frames.Index().First(image => image.Item.Turn == area._turn).Index)];

    // This line marked as running both ways, standing where it stands and an image of what this one is an image of.
    private MaskArea BothWays()
    {
        var copy = new MaskArea(Line!, _flipped) { RunsBothWays = true };
        return _turn == Turn.None ? copy : copy.ImageOf(Drawn, _turn, _aboutX, _aboutZ);
    }

    private bool SameOutline(MaskArea other)
    {
        if (_field != other._field) return false;
        switch (_field)
        {
            case Field.Ellipse:
                if (!Same(Centre, other.Centre)) return false;
                var shortest = Math.Min(Math.Min(_axes.RadiusX, _axes.RadiusZ), Math.Min(other._axes.RadiusX, other._axes.RadiusZ));
                var tolerance = 1e-9 / (shortest * shortest);
                return Array.TrueForAll(Reads, step => Math.Abs(Quadric(step) - other.Quadric(step)) <= tolerance);
            case Field.Polygon:
                return _points.Length == other._points.Length
                       && _points.All(point => other._points.Any(corner => Same(point, corner)));
            case Field.Line:
                if (_points.Length != other._points.Length || Math.Abs(Scale - other.Scale) > SameTolerance) return false;
                var reversed = _flipped != other._flipped;
                return _points.Zip(reversed ? other._points.Reverse() : other._points).All(pair => Same(pair.First, pair.Second));
            default:
                return true;
        }
    }

    private static bool Same((double X, double Z) one, (double X, double Z) other) =>
        new Vec3(one.X, 0, one.Z).Beside(new Vec3(other.X, 0, other.Z), SameTolerance);

    private double Quadric(Vec3 step)
    {
        var (x, z) = step.Moves(_axes.CentreX, _axes.CentreZ);
        return Math.Pow(_axes.Out(x, z), 2);
    }
}
