namespace PgmStudio.Geom;

/// <summary>A point against a polyline: distance to it, how far along as fraction and blocks, and its side.</summary>
/// <param name="Distance">Blocks to the nearest point on the line.</param>
/// <param name="Along">That point's share of the whole length.</param>
/// <param name="Arc">That point's distance along the line, in blocks.</param>
/// <param name="Side">+1 where the normal (−dz, dx) points, else −1.</param>
public readonly record struct PolylineHit(double Distance, double Along, double Arc, int Side);

/// <summary>Distance from a point to a polyline of <c>[x, z]</c> points, in two dimensions.</summary>
public static class Polyline
{
    private const double EndTolerance = 1e-9;

    /// <summary>The nearest point on <paramref name="centreline"/>; under two points, everything is infinitely far.</summary>
    public static PolylineHit Nearest(IReadOnlyList<double[]> centreline, double x, double z)
        => Locate(centreline, x, z, out _);

    /// <summary>As <see cref="Nearest"/>, and whether the point lies past either end of an open line.</summary>
    internal static PolylineHit Locate(IReadOnlyList<double[]> centreline, double x, double z, out bool pastEnd)
    {
        pastEnd = false;
        if (centreline.Count < 2) return new PolylineHit(double.MaxValue, 0, 0, 1);

        double best = double.MaxValue, bestArc = 0, walked = 0;
        var side = 1;
        var last = centreline.Count - 2;
        var closed = IsClosed(centreline);
        var end = centreline[0];
        for (var i = 0; i <= last; i++)
        {
            var start = end;
            end = centreline[i + 1];
            double ax = start[0], az = start[1], bx = end[0], bz = end[1];
            double vx = bx - ax, vz = bz - az;
            var lengthSq = vx * vx + vz * vz;
            var segment = Math.Sqrt(lengthSq);

            var foot = lengthSq > 1e-12 ? ((x - ax) * vx + (z - az) * vz) / lengthSq : 0;
            var t = Math.Clamp(foot, 0, 1);
            double dx = x - (ax + t * vx), dz = z - (az + t * vz);
            var distance = Math.Sqrt(dx * dx + dz * dz);
            if (distance < best)
            {
                best = distance;
                bestArc = walked + t * segment;
                side = vx * (z - az) - vz * (x - ax) >= 0 ? 1 : -1;
                pastEnd = !closed && ((i == 0 && foot * segment < -EndTolerance) || (i == last && (foot - 1) * segment > EndTolerance));
            }
            walked += segment;
        }
        return new PolylineHit(best, walked > 1e-12 ? bestArc / walked : 0, bestArc, side);
    }

    /// <summary>Whether a polyline ends where it starts, so it has no ends.</summary>
    public static bool IsClosed(IReadOnlyList<double[]> centreline)
        => centreline.Count > 2 && Math.Abs(centreline[0][0] - centreline[^1][0]) < 1e-9
                                && Math.Abs(centreline[0][1] - centreline[^1][1]) < 1e-9;

    /// <summary>The total length of a polyline.</summary>
    public static double Length(IReadOnlyList<double[]> centreline)
    {
        double total = 0;
        for (var i = 0; i < centreline.Count - 1; i++)
            total += Math.Sqrt(Sq(centreline[i + 1][0] - centreline[i][0]) + Sq(centreline[i + 1][1] - centreline[i][1]));
        return total;
    }

    private static double Sq(double v) => v * v;
}
