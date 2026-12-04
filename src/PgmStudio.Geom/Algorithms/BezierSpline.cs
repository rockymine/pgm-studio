namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// The natural cubic Bézier spline through a run of knots: one cubic per pair of neighbouring knots, the
/// inner control points solved so the curve's first and second derivatives run on through every knot and its
/// second derivative is zero at both ends. The parameter runs from 0 at the first knot to <c>knots − 1</c> at
/// the last, one unit per segment whatever the segment's length, and a parameter past either end extrapolates
/// the end segment's cubic.
/// </summary>
public sealed class BezierSpline
{
    private const int SamplesPerSegment = 200;

    private readonly Vec3[] _knots;
    private readonly Vec3[] _first;
    private readonly Vec3[] _second;

    /// <summary>The spline through <paramref name="knots"/>, two or more.</summary>
    public BezierSpline(IReadOnlyList<Vec3> knots)
    {
        if (knots.Count < 2) throw new ArgumentException("A spline needs two knots or more.", nameof(knots));
        _knots = [.. knots];
        var segments = _knots.Length - 1;
        _first = FirstControls(_knots);
        _second = new Vec3[segments];
        for (var i = 0; i < segments - 1; i++) _second[i] = _knots[i + 1] * 2 - _first[i + 1];
        _second[segments - 1] = (_knots[segments] + _first[segments - 1]) * 0.5;
        Length = Measure();
    }

    /// <summary>The knots the curve passes through, in order.</summary>
    public IReadOnlyList<Vec3> Knots => _knots;

    /// <summary>The number of segments, the parameter's last value.</summary>
    public int Segments => _knots.Length - 1;

    /// <summary>The curve's length, summed over 200 even steps of the parameter per segment.</summary>
    public double Length { get; }

    /// <summary>The point at parameter <paramref name="at"/>.</summary>
    public Vec3 Point(double at)
    {
        var segment = Math.Clamp((int)Math.Floor(at), 0, Segments - 1);
        var local = at - segment;
        var rest = 1 - local;
        return _knots[segment] * Math.Pow(rest, 3)
             + _first[segment] * (3 * (rest * rest) * local)
             + _second[segment] * (3 * rest * (local * local))
             + _knots[segment + 1] * Math.Pow(local, 3);
    }

    /// <summary><paramref name="count"/> points at even steps of the parameter from the first knot to the
    /// last, both included.</summary>
    public Vec3[] Sample(int count)
    {
        var points = new Vec3[count];
        var step = count == 1 ? 0 : (double)Segments / (count - 1);
        for (var i = 0; i < count; i++) points[i] = Point(i == count - 1 ? Segments : i * step);
        return points;
    }

    private double Measure()
    {
        var length = 0.0;
        var previous = Point(0);
        var steps = Segments * SamplesPerSegment;
        var step = (double)Segments / steps;
        for (var i = 1; i <= steps; i++)
        {
            var next = Point(i == steps ? Segments : i * step);
            length += (next - previous).Length;
            previous = next;
        }
        return length;
    }

    /// <summary>The first control point of every segment, by the tridiagonal solve the natural end
    /// conditions give.</summary>
    private static Vec3[] FirstControls(Vec3[] knots)
    {
        var segments = knots.Length - 1;
        if (segments == 1) return [Divided(knots[0] * 2 + knots[1], 3)];
        var rhs = new Vec3[segments];
        rhs[0] = knots[0] + knots[1] * 2;
        for (var i = 1; i < segments - 1; i++) rhs[i] = knots[i] * 4 + knots[i + 1] * 2;
        rhs[segments - 1] = (knots[segments - 1] * 8 + knots[segments]) * 0.5;
        var diagonal = new double[segments];
        Array.Fill(diagonal, 4.0);
        diagonal[0] = 2;
        diagonal[segments - 1] = 3.5;

        var upper = new double[segments];
        var carried = new Vec3[segments];
        upper[0] = 1 / diagonal[0];
        carried[0] = Divided(rhs[0], diagonal[0]);
        for (var i = 1; i < segments; i++)
        {
            var pivot = diagonal[i] - upper[i - 1];
            upper[i] = 1 / pivot;
            carried[i] = Divided(rhs[i] - carried[i - 1], pivot);
        }
        var controls = new Vec3[segments];
        controls[segments - 1] = carried[segments - 1];
        for (var i = segments - 2; i >= 0; i--) controls[i] = carried[i] - controls[i + 1] * upper[i];
        return controls;
    }

    private static Vec3 Divided(Vec3 vector, double by) => new(vector.X / by, vector.Y / by, vector.Z / by);
}
