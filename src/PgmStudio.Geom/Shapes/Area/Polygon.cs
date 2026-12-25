namespace PgmStudio.Geom;

/// <summary>
/// Polygon-ring primitives shared across the runtimes. The even-odd ray-cast here is the C# twin of JS
/// <c>geometry/polygon.js</c> <c>pointInRing</c> (the live-canvas copy stays in JS for the hot path).
/// </summary>
public static class Polygon
{
    /// <summary>Whether a point is inside a ring by the even-odd rule.</summary>
    public static bool Contains(IReadOnlyList<IReadOnlyList<double>> ring, double px, double pz)
    {
        var inside = false;
        if (ring.Count == 0) return inside;
        var before = ring[^1];
        var zj = before[1];
        for (var i = 0; i < ring.Count; i++)
        {
            var at = ring[i];
            var zi = at[1];
            if (zi > pz != zj > pz && px < (before[0] - at[0]) * (pz - zi) / (zj - zi) + at[0]) inside = !inside;
            (before, zj) = (at, zi);
        }
        return inside;
    }

    /// <summary>Row by row from the lowest corner, whether each cell centre passes <see cref="Contains"/>.</summary>
    public static bool[] CentresInside(IReadOnlyList<IReadOnlyList<double>> ring,
                                       int minX, int minZ, int maxX, int maxZ)
    {
        int width = Math.Max(0, maxX - minX + 1), depth = Math.Max(0, maxZ - minZ + 1);
        var inside = new bool[width * depth];
        var count = ring.Count;
        if (count == 0 || width == 0) return inside;

        var xs = new double[count];
        var zs = new double[count];
        for (var i = 0; i < count; i++) { xs[i] = ring[i][0]; zs[i] = ring[i][1]; }

        var crossings = new double[count];
        for (var row = 0; row < depth; row++)
        {
            double pz = minZ + row + 0.5;
            var found = 0;
            for (int i = 0, j = count - 1; i < count; j = i++)
                if (zs[i] > pz != zs[j] > pz)
                    crossings[found++] = (xs[j] - xs[i]) * (pz - zs[i]) / (zs[j] - zs[i]) + xs[i];
            if (found == 0) continue;
            Array.Sort(crossings, 0, found);

            // A centre is inside when an odd number of crossings lie strictly to its right.
            var passed = 0;
            var offset = row * width;
            for (var column = 0; column < width; column++)
            {
                double px = minX + column + 0.5;
                while (passed < found && crossings[passed] <= px) passed++;
                inside[offset + column] = ((found - passed) & 1) == 1;
            }
        }
        return inside;
    }

    /// <summary>The middle of the area inside <paramref name="ring"/>; the mean of its corners where it has none.</summary>
    public static (double X, double Z) Centroid(IReadOnlyList<double[]> ring)
    {
        double twiceArea = 0, sumX = 0, sumZ = 0;
        for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
        {
            var cross = ring[j][0] * ring[i][1] - ring[i][0] * ring[j][1];
            twiceArea += cross;
            sumX += (ring[j][0] + ring[i][0]) * cross;
            sumZ += (ring[j][1] + ring[i][1]) * cross;
        }
        return Math.Abs(twiceArea) < 1e-9
            ? (ring.Average(corner => corner[0]), ring.Average(corner => corner[1]))
            : (sumX / (3 * twiceArea), sumZ / (3 * twiceArea));
    }

    /// <summary>Whether the closed polyline <paramref name="ring"/> crosses itself; two edges that only touch do not cross.</summary>
    public static bool SelfIntersects(IReadOnlyList<IReadOnlyList<double>> ring) => SelfCrossing(ring) is not null;

    /// <summary>Where the closed polyline <paramref name="ring"/> first crosses itself, as
    /// <see cref="SelfIntersects"/> reads a crossing, or null where it does not.</summary>
    public static (double X, double Z)? SelfCrossing(IReadOnlyList<IReadOnlyList<double>> ring)
    {
        var n = ring.Count;
        for (var i = 0; i < n; i++)
            for (var j = i + 2; j < n; j++)
            {
                if (i == 0 && j == n - 1) continue;                  // the closing edge meets the first
                var (a, b, c, d) = (ring[i], ring[(i + 1) % n], ring[j], ring[(j + 1) % n]);
                if (SegmentsCross(a, b, c, d)) return CrossingOf(a, b, c, d);
            }
        return null;
    }

    private static (double X, double Z) CrossingOf(
        IReadOnlyList<double> a, IReadOnlyList<double> b, IReadOnlyList<double> c, IReadOnlyList<double> d)
    {
        double abX = b[0] - a[0], abZ = b[1] - a[1], cdX = d[0] - c[0], cdZ = d[1] - c[1];
        var share = ((c[0] - a[0]) * cdZ - (c[1] - a[1]) * cdX) / (abX * cdZ - abZ * cdX);
        return (a[0] + share * abX, a[1] + share * abZ);
    }

    /// <summary>Whether segments <c>a→b</c> and <c>c→d</c> properly cross — each straddles the other's line.
    /// A shared or collinear endpoint reads as no crossing.</summary>
    public static bool SegmentsCross(
        IReadOnlyList<double> a, IReadOnlyList<double> b, IReadOnlyList<double> c, IReadOnlyList<double> d) =>
        Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0;

    private static double Side(IReadOnlyList<double> p, IReadOnlyList<double> q, IReadOnlyList<double> r) =>
        Math.Sign((q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0]));
}
