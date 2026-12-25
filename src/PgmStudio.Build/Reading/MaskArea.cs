using PgmStudio.Geom;

namespace PgmStudio.Build.Reading;

/// <summary>
/// How strongly a modifier works at a point of its outline, measured as <see cref="E"/>: 0 at the middle or deepest
/// point, 1 on the rim and over 1 outside it. An ellipse measures in its own radii, a polygon in units of its deepest
/// interior point, and a line in units of half its width.
/// </summary>
public sealed class MaskArea
{
    private const double SameTolerance = 1e-6;
    private static readonly Vec3[] Reads = [new(1, 0, 0), new(0, 0, 1), new(1, 0, 1)];

    private readonly Shape? _shape;
    private IReadOnlyList<double[]>? _rim;
    private bool _flipped;
    private Turn _turn;
    private Fold _folded = Fold.None;
    private double _aboutX, _aboutZ;

    /// <summary>What the mask is drawn as: a line, or an area (the board is the area of all the ground).</summary>
    public ShapeKind Kind => _shape?.Kind ?? ShapeKind.Area;

    /// <summary>Whether the mask is all the ground there is.</summary>
    public bool IsBoard => _shape is null;

    /// <summary>The outline as the author drew it: this one, or the area this one is an image of.</summary>
    public MaskArea Drawn { get; private set; }

    /// <summary>The line of a line mask, with the heights its points state; null for any other outline.</summary>
    public Shape? Line => Kind == ShapeKind.Line ? _shape : null;

    /// <summary>How many blocks one unit of <see cref="E"/> spans, for an operation that measures in blocks: the
    /// longer radius of an ellipse, the deepest interior distance of a polygon (at least one), half the width of a
    /// line, one for a board.</summary>
    public double Scale { get; }

    /// <summary>Whether an image of this line runs back along it (<see cref="Fold.RunsBack"/>).</summary>
    public bool RunsBothWays { get; private init; }

    private MaskArea(Shape? shape, double scale) => (_shape, Scale, Drawn) = (shape, scale, this);

    /// <summary>All the ground there is, at full strength everywhere.</summary>
    public static MaskArea Board { get; } = new(null, 1);

    /// <summary>The mask of a shape: an ellipse measured in radii, a line from its centreline, an area from its rim.</summary>
    public static MaskArea Of(Shape shape)
    {
        switch (shape)
        {
            case { Kind: ShapeKind.Line, Points.Count: < 2 }:
                throw new ArgumentException("A line needs two points.", nameof(shape));
            case { Kind: ShapeKind.Line, HalfWidth: not > 0 }:
                throw new ArgumentOutOfRangeException(nameof(shape), "A line needs a positive width.");
            case { Kind: ShapeKind.Line }:
                return new(shape, shape.HalfWidth);
            case { Kind: ShapeKind.Area, Axes: { } axes }:
                return axes is { RadiusX: > 0, RadiusZ: > 0 } ? new(shape, Math.Max(axes.RadiusX, axes.RadiusZ))
                    : throw new ArgumentOutOfRangeException(nameof(shape), "An ellipse needs positive radii.");
            case { Kind: ShapeKind.Area }:
                return shape.Outline.Count >= 3 ? new(shape, Deepest(shape))
                    : throw new ArgumentException("A polygon needs three points.", nameof(shape));
            default:
                throw new ArgumentException("A mask is a line or an area.", nameof(shape));
        }
    }

    private static double Deepest(Shape area)
    {
        var rim = Rim(area);
        return area.Cells().Select(column => column.Centre)
            .Select(centre => Polyline.Nearest(rim, centre[0], centre[1]).Distance).Append(1).Max();
    }

    private static IReadOnlyList<double[]> Rim(Shape area) => [.. area.Outline, area.Outline[0]];

    /// <summary>A line's length in blocks, 0 for any other outline.</summary>
    public double Length => Line?.Arcs[^1] ?? 0;

    /// <summary>The middle of the outline (<see cref="Shape.Centre"/>), the origin for a board.</summary>
    public (double X, double Z) Centre => _shape?.Centre ?? (0, 0);

    /// <summary>Where a point stands against a line mask, its hand as the image runs; only a line answers.</summary>
    public PolylineHit Fix(double x, double z)
    {
        if (Line is not { } line) throw new InvalidOperationException("Only a line has a side and a run.");
        var hit = Polyline.Nearest(line.Points, x, z);
        return _flipped ? hit with { Side = -hit.Side } : hit;
    }

    /// <summary>A line as a Catmull-Rom curve through its points, with a sample about every
    /// <paramref name="step"/> blocks; any other outline is returned as it is.</summary>
    public MaskArea Smoothed(double step) => Line is not { Points.Count: > 2 } line ? this
        : Standing(new(Shape.Line(Curve(line.Points, step), Scale), Scale) { RunsBothWays = RunsBothWays });

    private static List<double[]> Curve(IReadOnlyList<double[]> points, double step)
    {
        double[][] padded = [points[0], .. points, points[^1]];
        var curve = new List<double[]>();
        for (var i = 1; i < padded.Length - 2; i++)
        {
            double[] p0 = padded[i - 1], p1 = padded[i], p2 = padded[i + 1], p3 = padded[i + 2];
            var samples = Math.Max(2, (int)(Polyline.Length([p1, p2]) / step));
            for (var k = 0; k < samples; k++)
            {
                double t = (double)k / samples, t2 = t * t, t3 = t2 * t;
                double Spline(double a, double b, double c, double d) =>
                    0.5 * (2 * b + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (-a + 3 * b - 3 * c + d) * t3);
                curve.Add([Spline(p0[0], p1[0], p2[0], p3[0]), Spline(p0[1], p1[1], p2[1], p3[1])]);
            }
        }
        curve.Add(points[^1][..2]);
        return curve;
    }

    // The outline given, standing as this one does: its hand, and the image it is of what is drawn.
    private MaskArea Standing(MaskArea outline)
    {
        outline._flipped = _flipped;
        return _turn == Turn.None ? outline : outline.ImageOf(Drawn, _turn, _aboutX, _aboutZ);
    }

    /// <summary>How far out the point lies: 0 at the middle, 1 on the rim, over 1 outside.</summary>
    public double E(double x, double z)
    {
        if (_shape is null) return 0;
        if (Kind == ShapeKind.Line) return Fix(x, z).Distance / Scale;
        if (_shape.Axes is { } axes) return axes.Out(x, z);
        var edge = Polyline.Nearest(_rim ??= Rim(_shape), x, z).Distance / Scale;
        return Polygon.Contains(_shape.Outline, x, z) ? Math.Max(0, 1 - edge) : 1 + edge;
    }

    /// <summary>Whether the area holds the point, its rim counted where <paramref name="edge"/> is true.</summary>
    public bool Holds(double x, double z, bool edge = true) => Holds(x, z, _shape?.Axes is null ? E(x, z) : 0, edge);

    private bool Holds(double x, double z, double e, bool edge) =>
        _shape?.Axes is { } axes ? (axes with { Edge = edge }).Contains(x, z) : edge ? e <= 1 : e < 1;

    /// <summary>This area after a turn about a centre, its distances measured from the image's own middle.</summary>
    public MaskArea Image(Turn turn, double centreX, double centreZ) => _shape is null ? this
        : new MaskArea(_shape.Turned(turn, centreX, centreZ), Scale) { _flipped = Line is not null && _flipped ^ turn.Reflects() }
            .ImageOf(this, turn, centreX, centreZ);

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
        new(null, 1) { _folded = fold, _aboutX = fold.CentreX, _aboutZ = fold.CentreZ };

    /// <summary>The box one <see cref="Scale"/> round an ellipse's centre whatever its turn, or the bounds of any other
    /// outline; null for a board.</summary>
    public Rectangle? Reach => _shape?.Axes is { } axes
        ? new Rectangle(axes.CentreX, axes.CentreZ, axes.CentreX, axes.CentreZ).Grown(Scale) : _shape?.Bounds;

    /// <summary>The columns whose centre lies inside the outline, x by x, with <see cref="E"/> there; none for a board.</summary>
    public IEnumerable<(Column Column, double E)> Cells()
    {
        if (Reach is not { } bounds) yield break;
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
                var image = area.Image(turn, fold.CentreX, fold.CentreZ);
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
    private MaskArea BothWays() => Standing(new(_shape, Scale) { RunsBothWays = true });

    private bool SameOutline(MaskArea other)
    {
        if (_shape is not { } shape || other._shape is not { } drawn) return IsBoard && other.IsBoard;
        if (shape.Kind != drawn.Kind) return false;
        if (shape.Axes is { } axes && drawn.Axes is { } others)
        {
            if (!Same(Centre, other.Centre)) return false;
            var shortest = Math.Min(Math.Min(axes.RadiusX, axes.RadiusZ), Math.Min(others.RadiusX, others.RadiusZ));
            return Array.TrueForAll(Reads, step => Math.Abs(Quadric(axes, step) - Quadric(others, step)) <= 1e-9 / (shortest * shortest));
        }
        if (Line is not null)
            return shape.Points.Count == drawn.Points.Count && Math.Abs(Scale - other.Scale) <= SameTolerance
                && shape.Points.Zip(_flipped != other._flipped ? drawn.Points.Reverse() : drawn.Points).All(pair => Same(pair.First, pair.Second));
        return shape.Outline.Count == drawn.Outline.Count
               && shape.Outline.All(point => drawn.Outline.Any(corner => Same(point, corner)));
    }

    private static bool Same(double[] one, double[] other) => Same((one[0], one[1]), (other[0], other[1]));

    private static bool Same((double X, double Z) one, (double X, double Z) other) =>
        new Vec3(one.X, 0, one.Z).Beside(new Vec3(other.X, 0, other.Z), SameTolerance);

    private static double Quadric(Ellipse axes, Vec3 step)
    {
        var (x, z) = step.Moves(axes.CentreX, axes.CentreZ);
        return Math.Pow(axes.Out(x, z), 2);
    }
}
