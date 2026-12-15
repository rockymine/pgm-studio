namespace PgmStudio.Geom.Relief;

/// <summary>A point against a line mask: its distance in blocks, the arc length to its nearest point, and its hand (+1 right).</summary>
public readonly record struct LineFix(double Distance, double Along, int Side);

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

    private readonly double _centreX, _centreZ, _radiusX, _radiusZ;
    private readonly double _alongXx, _alongXz, _alongZx, _alongZz;
    private readonly (double X, double Z)[] _points = [];
    private readonly double[] _arc = [];
    private readonly bool _flipped;
    private string? _axis;
    private string[] _folding = [];
    private double _aboutX, _aboutZ;

    private enum Field { Ellipse, Polygon, Board, Line }

    private readonly Field _field;

    /// <summary>What the mask is drawn as: a line, or an area (the board is the area of all the ground).</summary>
    public ShapeKind Kind => _field == Field.Line ? ShapeKind.Line : ShapeKind.Area;

    /// <summary>Whether the mask is all the ground there is.</summary>
    public bool IsBoard => _field == Field.Board;

    /// <summary>The outline as the author drew it: this one, or the area this one is an image of.</summary>
    public MaskArea Drawn { get; private set; }

    /// <summary>How many blocks one unit of <see cref="E"/> spans, for an operation that measures in blocks: the
    /// longer radius of an ellipse, the deepest interior distance of a polygon (at least one), half the width of a
    /// line, one for a board.</summary>
    public double Scale { get; }

    /// <summary>Whether the symmetry the mask is fanned by carries this line onto itself run the other way
    /// (<see cref="Symmetry.Reverses"/>), its first point landing on its last: what flows along it falls toward
    /// both its ends at once, so a course down it holds one level.</summary>
    public bool RunsBothWays { get; private init; }

    private MaskArea(Field field, double scale) { _field = field; Scale = scale; Drawn = this; }

    private MaskArea(double centreX, double centreZ, double radiusX, double radiusZ,
                     (double X, double Z) alongX, (double X, double Z) alongZ)
    {
        _field = Field.Ellipse;
        Drawn = this;
        (_centreX, _centreZ, _radiusX, _radiusZ) = (centreX, centreZ, radiusX, radiusZ);
        (_alongXx, _alongXz, _alongZx, _alongZz) = (alongX.X, alongX.Z, alongZ.X, alongZ.Z);
        Scale = Math.Max(radiusX, radiusZ);
    }

    private MaskArea((double X, double Z)[] points, double scale)
    {
        _field = Field.Polygon;
        Drawn = this;
        _points = points;
        Scale = scale;
    }

    private MaskArea((double X, double Z)[] points, double halfWidth, bool flipped)
    {
        _field = Field.Line;
        Drawn = this;
        _points = points;
        _flipped = flipped;
        Scale = halfWidth;
        _arc = new double[points.Length];
        for (var i = 1; i < points.Length; i++)
            _arc[i] = _arc[i - 1] + double.Hypot(points[i].X - points[i - 1].X, points[i].Z - points[i - 1].Z);
    }

    /// <summary>All the ground there is, at full strength everywhere.</summary>
    public static MaskArea Board { get; } = new(Field.Board, 1);

    /// <summary>The mask of a shape: an ellipse measured in radii, a line from its centreline, an area from its rim.</summary>
    public static MaskArea Of(Shape shape) => shape switch
    {
        { Kind: ShapeKind.Line } => LineOf(shape.Points.Select(point => (point[0], point[1])), 2 * shape.HalfWidth),
        { Kind: ShapeKind.Area, Axes: { } axes } =>
            EllipseOf(axes.CentreX, axes.CentreZ, axes.RadiusX, axes.RadiusZ, axes.TurnDegrees),
        { Kind: ShapeKind.Area } => PolygonOf(shape.Outline.Select(point => (point[0], point[1]))),
        _ => throw new ArgumentException("A mask is a line or an area.", nameof(shape)),
    };

    private static MaskArea EllipseOf(double centreX, double centreZ, double radiusX, double radiusZ, double angleDegrees)
    {
        if (!(radiusX > 0) || !(radiusZ > 0))
            throw new ArgumentOutOfRangeException(nameof(radiusX), "An ellipse needs positive radii.");
        var turn = angleDegrees * Math.PI / 180;
        double cos = Math.Cos(turn), sin = Math.Sin(turn);
        return new MaskArea(centreX, centreZ, radiusX, radiusZ, (cos, sin), (-sin, cos));
    }

    private static MaskArea PolygonOf(IEnumerable<(double X, double Z)> points)
    {
        var outline = points.ToArray();
        if (outline.Length < 3) throw new ArgumentException("A polygon needs three points.", nameof(points));
        double deepest = 1;
        var (minX, minZ, maxX, maxZ) = PgmRectangle.Around(outline);
        for (var x = Math.Floor(minX) + 0.5; x <= maxX; x += 1)
            for (var z = Math.Floor(minZ) + 0.5; z <= maxZ; z += 1)
            {
                var (inside, edge) = Measure(outline, x, z);
                if (inside && edge > deepest) deepest = edge;
            }
        return new MaskArea(outline, deepest);
    }

    private static MaskArea LineOf(IEnumerable<(double X, double Z)> points, double width)
    {
        var path = points.ToArray();
        if (path.Length < 2) throw new ArgumentException("A line needs two points.", nameof(points));
        if (!(width > 0)) throw new ArgumentOutOfRangeException(nameof(width), "A line needs a positive width.");
        return new MaskArea(path, width / 2, false);
    }

    /// <summary>The points of a line or a polygon, in the order they were drawn; empty for any other outline.</summary>
    public IReadOnlyList<(double X, double Z)> Points => _field is Field.Line or Field.Polygon ? _points : [];

    /// <summary>A line's length in blocks, 0 for any other outline.</summary>
    public double Length => _field == Field.Line ? _arc[^1] : 0;

    /// <summary>The middle of the outline: an ellipse's centre, a polygon's centroid, the midpoint of a line's
    /// length; the origin for a board.</summary>
    public (double X, double Z) Centre
    {
        get
        {
            switch (_field)
            {
                case Field.Ellipse:
                    return (_centreX, _centreZ);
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
                    return PointAt(_arc[^1] / 2);
                default:
                    return (0, 0);
            }
        }
    }

    /// <summary>The point on a line at an arc length from its first point, clamped to its ends.</summary>
    public (double X, double Z) PointAt(double arc)
    {
        var segment = 1;
        while (segment < _points.Length - 1 && _arc[segment] < arc) segment++;
        var span = _arc[segment] - _arc[segment - 1];
        var blend = span > 0 ? Math.Clamp((arc - _arc[segment - 1]) / span, 0, 1) : 0;
        return (_points[segment - 1].X + (_points[segment].X - _points[segment - 1].X) * blend,
                _points[segment - 1].Z + (_points[segment].Z - _points[segment - 1].Z) * blend);
    }

    /// <summary>Where a point stands against a line. Only a line answers.</summary>
    public LineFix Fix(double x, double z)
    {
        if (_field != Field.Line) throw new InvalidOperationException("Only a line has a side and a run.");
        var best = double.PositiveInfinity;
        var along = 0.0;
        var right = 1;
        for (var i = 1; i < _points.Length; i++)
        {
            var (ax, az) = _points[i - 1];
            var (bx, bz) = _points[i];
            double dx = bx - ax, dz = bz - az, lengthSquared = dx * dx + dz * dz;
            var at = lengthSquared > 0 ? Math.Clamp(((x - ax) * dx + (z - az) * dz) / lengthSquared, 0, 1) : 0;
            var distance = double.Hypot(x - (ax + at * dx), z - (az + at * dz));
            if (distance >= best) continue;
            best = distance;
            along = _arc[i - 1] + at * (_arc[i] - _arc[i - 1]);
            right = dx * (z - az) - dz * (x - ax) >= 0 ? 1 : -1;
        }
        return new LineFix(best, along, _flipped ? -right : right);
    }

    /// <summary>A line as a Catmull-Rom curve through its points, sampled about every
    /// <paramref name="step"/> blocks; any other outline is returned as it is.</summary>
    public MaskArea Smoothed(double step)
    {
        if (_field != Field.Line || _points.Length < 3) return this;
        var padded = new List<(double X, double Z)> { _points[0] };
        padded.AddRange(_points);
        padded.Add(_points[^1]);
        var curve = new List<(double X, double Z)>();
        for (var i = 1; i < padded.Count - 2; i++)
        {
            var (p0, p1, p2, p3) = (padded[i - 1], padded[i], padded[i + 1], padded[i + 2]);
            var samples = Math.Max(2, (int)(double.Hypot(p2.X - p1.X, p2.Z - p1.Z) / step));
            for (var k = 0; k < samples; k++)
            {
                double t = (double)k / samples, t2 = t * t, t3 = t2 * t;
                double Spline(double a, double b, double c, double d) =>
                    0.5 * (2 * b + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (-a + 3 * b - 3 * c + d) * t3);
                curve.Add((Spline(p0.X, p1.X, p2.X, p3.X), Spline(p0.Z, p1.Z, p2.Z, p3.Z)));
            }
        }
        curve.Add(_points[^1]);
        var smoothed = new MaskArea([.. curve], Scale, _flipped) { RunsBothWays = RunsBothWays };
        return _axis is null ? smoothed : smoothed.ImageOf(Drawn, _axis, _aboutX, _aboutZ);
    }

    /// <summary>How far out the point lies: 0 at the middle, 1 on the rim, over 1 outside.</summary>
    public double E(double x, double z)
    {
        switch (_field)
        {
            case Field.Line:
                return Fix(x, z).Distance / Scale;
            case Field.Ellipse:
                var (dx, dz) = (x - _centreX, z - _centreZ);
                return double.Hypot((dx * _alongXx + dz * _alongXz) / _radiusX,
                                    (dx * _alongZx + dz * _alongZz) / _radiusZ);
            case Field.Polygon:
                var (inside, edge) = Measure(_points, x, z);
                return inside ? Math.Max(0, 1 - edge / Scale) : 1 + edge / Scale;
            default:
                return 0;
        }
    }

    /// <summary>This area as it stands under one concrete symmetry axis about a centre
    /// (<see cref="Symmetry.Apply"/>), measuring the same distances from the image's own middle. A board is its
    /// own image.</summary>
    public MaskArea Image(string axis, double centreX, double centreZ) =>
        _field == Field.Board ? this : Imaged(axis, centreX, centreZ).ImageOf(this, axis, centreX, centreZ);

    private MaskArea Imaged(string axis, double centreX, double centreZ)
    {
        switch (_field)
        {
            case Field.Ellipse:
                var middle = Symmetry.Apply(_centreX, _centreZ, axis, centreX, centreZ);
                var alongX = Symmetry.Apply(_centreX + _alongXx, _centreZ + _alongXz, axis, centreX, centreZ);
                var alongZ = Symmetry.Apply(_centreX + _alongZx, _centreZ + _alongZz, axis, centreX, centreZ);
                return new MaskArea(middle.X, middle.Z, _radiusX, _radiusZ,
                                    (alongX.X - middle.X, alongX.Z - middle.Z),
                                    (alongZ.X - middle.X, alongZ.Z - middle.Z));
            case Field.Polygon:
                return new MaskArea([.. _points.Select(p => Symmetry.Apply(p.X, p.Z, axis, centreX, centreZ))], Scale);
            case Field.Line:
                return new MaskArea([.. _points.Select(p => Symmetry.Apply(p.X, p.Z, axis, centreX, centreZ))], Scale,
                                    _flipped ^ (Symmetry.Normal(axis) is not null));
            default:
                return this;
        }
    }

    private MaskArea ImageOf(MaskArea drawn, string axis, double centreX, double centreZ)
    {
        (Drawn, _axis, _aboutX, _aboutZ) = (drawn, axis, centreX, centreZ);
        return this;
    }

    /// <summary>The point of the drawn outline's frame (<see cref="Drawn"/>) that a point of this one is the image
    /// of, and the axis that carries it back here (null where the two frames are one). A drawn outline answers the
    /// point itself; a board folded by a symmetry answers the member of the point's orbit that stands for all of
    /// it. An operation that scatters or reads noise reads it there, so every image comes out as the same shape.</summary>
    public (double X, double Z, string? Axis) ToDrawn(double x, double z)
    {
        if (_axis is not null)
        {
            var (drawnX, drawnZ) = Symmetry.Apply(x, z, Symmetry.Inverse(_axis), _aboutX, _aboutZ);
            return (drawnX, drawnZ, _axis);
        }
        var best = (X: x, Z: z, Axis: (string?)null);
        foreach (var axis in _folding)
        {
            var (imageX, imageZ) = Symmetry.Apply(x, z, axis, _aboutX, _aboutZ);
            if (imageZ < best.Z - SameTolerance || (Math.Abs(imageZ - best.Z) <= SameTolerance && imageX < best.X - SameTolerance))
                best = (imageX, imageZ, Symmetry.Inverse(axis));
        }
        return best;
    }

    /// <summary>Where a point of the drawn outline's frame stands here, carried by the axis
    /// <see cref="ToDrawn"/> answered.</summary>
    public (double X, double Z) FromDrawn(double x, double z, string? axis) =>
        axis is null ? (x, z) : Symmetry.Apply(x, z, axis, _aboutX, _aboutZ);

    /// <summary>The board folded by a symmetry's axes about a centre: it measures as the board does, and reads
    /// its noise at one member of each orbit (<see cref="ToDrawn"/>).</summary>
    public static MaskArea FoldedBoard(IReadOnlyList<string> axes, double centreX, double centreZ) =>
        new(Field.Board, 1) { _folding = [.. axes], _aboutX = centreX, _aboutZ = centreZ };

    /// <summary>The bounds of the outline in blocks, a line's and an ellipse's widened by its scale; null for a board.</summary>
    public PgmRectangle? Bounds => _field switch
    {
        Field.Ellipse => new PgmRectangle(_centreX, _centreZ, _centreX, _centreZ).Grown(Scale),
        Field.Polygon => PgmRectangle.Around(_points),
        Field.Line => PgmRectangle.Around(_points).Grown(Scale),
        _ => null,
    };

    /// <summary>The areas and each of their images under every axis, in order, without any outline twice: an
    /// area standing on the symmetry, or an image the author also drew, would otherwise count double wherever
    /// areas add or melt. A line some axis carries onto itself run backwards stands, with its images, as
    /// <see cref="RunsBothWays"/>.</summary>
    public static List<MaskArea> Fanned(IEnumerable<MaskArea> areas, IReadOnlyList<string> axes, double centreX, double centreZ)
    {
        var fanned = new List<MaskArea>();
        foreach (var area in areas)
        {
            if (area.IsBoard)
            {
                if (!fanned.Any(area.SameOutline)) fanned.Add(axes.Count > 0 ? FoldedBoard(axes, centreX, centreZ) : area);
                continue;
            }
            var bothWays = area._field == Field.Line
                           && axes.Any(axis => Symmetry.Reverses(area._points, axis, centreX, centreZ));
            var drawn = bothWays ? area.BothWays() : area;
            if (!fanned.Any(drawn.SameOutline)) fanned.Add(drawn);
            foreach (var axis in axes)
            {
                var image = area.Image(axis, centreX, centreZ);
                if (bothWays) image = image.BothWays();
                if (!fanned.Any(image.SameOutline)) fanned.Add(image);
            }
        }
        return fanned;
    }

    // This line marked as running both ways, standing where it stands and an image of what this one is an image of.
    private MaskArea BothWays()
    {
        var copy = new MaskArea(_points, Scale, _flipped) { RunsBothWays = true };
        return _axis is null ? copy : copy.ImageOf(Drawn, _axis, _aboutX, _aboutZ);
    }

    /// <summary>Whether two areas measure every point the same way. An ellipse is its centre and the quadratic
    /// form of its radii, which a half turn, a swap of the two radii or any turn of a circle leaves alone.</summary>
    private bool SameOutline(MaskArea other)
    {
        if (_field != other._field) return false;
        switch (_field)
        {
            case Field.Ellipse:
                if (Math.Abs(_centreX - other._centreX) > SameTolerance || Math.Abs(_centreZ - other._centreZ) > SameTolerance)
                    return false;
                var (form, otherForm) = (Form(), other.Form());
                var shortest = Math.Min(Math.Min(_radiusX, _radiusZ), Math.Min(other._radiusX, other._radiusZ));
                var tolerance = 1e-9 / (shortest * shortest);
                return Math.Abs(form.Xx - otherForm.Xx) <= tolerance
                       && Math.Abs(form.Xz - otherForm.Xz) <= tolerance
                       && Math.Abs(form.Zz - otherForm.Zz) <= tolerance;
            case Field.Polygon:
                return _points.Length == other._points.Length
                       && _points.All(p => other._points.Any(q => Math.Abs(p.X - q.X) <= SameTolerance
                                                                  && Math.Abs(p.Z - q.Z) <= SameTolerance));
            case Field.Line:
                if (_points.Length != other._points.Length || Math.Abs(Scale - other.Scale) > SameTolerance) return false;
                var reversed = _flipped != other._flipped;
                return _points.Select((p, i) => (p, q: other._points[reversed ? _points.Length - 1 - i : i]))
                              .All(pair => Math.Abs(pair.p.X - pair.q.X) <= SameTolerance
                                           && Math.Abs(pair.p.Z - pair.q.Z) <= SameTolerance);
            default:
                return true;
        }
    }

    private (double Xx, double Xz, double Zz) Form()
    {
        double inverseX = 1 / (_radiusX * _radiusX), inverseZ = 1 / (_radiusZ * _radiusZ);
        return (_alongXx * _alongXx * inverseX + _alongZx * _alongZx * inverseZ,
                _alongXx * _alongXz * inverseX + _alongZx * _alongZz * inverseZ,
                _alongXz * _alongXz * inverseX + _alongZz * _alongZz * inverseZ);
    }

    private static (bool Inside, double Edge) Measure((double X, double Z)[] outline, double x, double z)
    {
        var inside = false;
        var edge = double.PositiveInfinity;
        for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
        {
            var (ax, az) = outline[j];
            var (bx, bz) = outline[i];
            edge = Math.Min(edge, SegmentDistance(x, z, ax, az, bx, bz));
            if ((bz > z) != (az > z) && x < (ax - bx) * (z - bz) / (az - bz) + bx) inside = !inside;
        }
        return (inside, edge);
    }

    private static double SegmentDistance(double px, double pz, double ax, double az, double bx, double bz)
    {
        double dx = bx - ax, dz = bz - az, lengthSquared = dx * dx + dz * dz;
        var along = lengthSquared > 0 ? Math.Clamp(((px - ax) * dx + (pz - az) * dz) / lengthSquared, 0, 1) : 0;
        return double.Hypot(px - (ax + along * dx), pz - (az + along * dz));
    }
}
