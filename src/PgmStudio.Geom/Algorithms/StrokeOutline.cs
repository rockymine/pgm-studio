using PgmStudio.Fields.Noise;

namespace PgmStudio.Geom.Algorithms;

/// <summary>How a stroke's two long edges are drawn — the only thing that separates the variants of a stroke
/// that are still one closed band. <see cref="Solid"/> holds one width the whole way; <see cref="Rough"/> lets
/// the width wander so the outline reads organic rather than ruled; <see cref="Tapered"/> varies it along the
/// stroke, fat in the middle and thin at the ends.</summary>
public enum StrokeEdge { Solid, Rough, Tapered }

/// <summary>How a line stops at its first and last point: cut square there, or rounded by a half circle of its half-width.</summary>
public enum LineEnds { Square, Round }

/// <summary>The closed outline of a line's band, its ends square or round, and the half-width the band reaches along it.</summary>
public static class StrokeOutline
{
    private const int RoughPeriod = 8;
    private const double RoughSwing = 0.45;    // how much of the width a rough edge may gain or lose
    private const int RoughSide = 512;
    private const double TaperEnds = 0.35;     // what is left of the width where a tapered stroke runs out
    private const int CapSteps = 8;

    /// <summary>The closed outline <paramref name="radius"/> blocks to each side of the line; empty for a bare line.</summary>
    public static List<double[]> Ring(IReadOnlyList<double[]> centerline, double radius, StrokeEdge edge, uint seed,
                                      LineEnds ends = LineEnds.Square)
    {
        if (centerline.Count < 2 || radius <= 0) return [];
        var count = centerline.Count;
        var ring = edge == StrokeEdge.Solid
            ? Ribbon.Uniform(centerline, radius * 2)
            : Ribbon.Varied(centerline,
                [.. Enumerable.Range(0, count).Select(at => HalfWidth(radius, edge, seed, at, count, 1))],
                [.. Enumerable.Range(0, count).Select(at => HalfWidth(radius, edge, seed, at, count, -1))]);
        if (ends == LineEnds.Square || ring.Count != 2 * count || Polyline.IsClosed(centerline)) return ring;
        ring.InsertRange(count, Cap(centerline[^1], ring[count - 1], ring[count]));
        ring.AddRange(Cap(centerline[0], ring[^1], ring[0]));
        return ring;
    }

    private static IEnumerable<double[]> Cap(double[] centre, double[] from, double[] to)
    {
        double fromX = from[0] - centre[0], fromZ = from[1] - centre[1], toX = to[0] - centre[0], toZ = to[1] - centre[1];
        var start = Math.Atan2(fromZ, fromX);
        var (fromRadius, toRadius) = (double.Hypot(fromX, fromZ), double.Hypot(toX, toZ));
        for (var step = 1; step < CapSteps; step++)
        {
            var share = step / (double)CapSteps;
            var angle = start - Math.PI * share;
            var reach = fromRadius + (toRadius - fromRadius) * share;
            yield return [centre[0] + reach * Math.Cos(angle), centre[1] + reach * Math.Sin(angle)];
        }
    }

    /// <summary>The half-width at <paramref name="position"/> points along a centreline of <paramref name="count"/>
    /// points, on the side <paramref name="side"/> names (<see cref="PolylineHit.Side"/>).</summary>
    public static double HalfWidth(double radius, StrokeEdge edge, uint seed, double position, int count, int side)
    {
        switch (edge)
        {
            case StrokeEdge.Tapered:
                var along = count > 1 ? position / (count - 1) : 0;
                return radius * (TaperEnds + (1 - TaperEnds) * Math.Sin(Math.PI * along));
            case StrokeEdge.Rough:
                var row = side >= 0 ? 0 : RoughSide;
                var below = (int)Math.Floor(position);
                var blend = position - below;
                double Wander(int at) => 1 - RoughSwing + 2 * RoughSwing * PatternNoise.Value(at, row, seed, RoughPeriod);
                return radius * (blend <= 0 ? Wander(below) : Wander(below) * (1 - blend) + Wander(below + 1) * blend);
            default:
                return radius;
        }
    }
}
