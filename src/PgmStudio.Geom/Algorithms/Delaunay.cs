namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// The Delaunay triangulation of a set of <c>[x, z]</c> points, by Bowyer–Watson insertion: each point in turn
/// removes the triangles whose circumcircle holds it and fans the hole it leaves to itself. The triangles are
/// index triples into the points, counter-clockwise, in the shape <see cref="Triangulation.Interpolate"/> and
/// <see cref="Triangulation.Raster"/> read heights over. A point equal to an earlier one is left out; fewer than
/// three points, or all of them on one line, answer no triangle.
/// </summary>
public static class Delaunay
{
    private const double Reach = 1000;

    /// <summary>The triangles over <paramref name="points"/>, covering their convex hull.</summary>
    public static List<(int A, int B, int C)> Triangulate(IReadOnlyList<double[]> points)
    {
        var count = points.Count;
        var result = new List<(int A, int B, int C)>();
        if (count < 3) return result;

        double minX = double.MaxValue, minZ = double.MaxValue, maxX = double.MinValue, maxZ = double.MinValue;
        foreach (var point in points)
        {
            minX = Math.Min(minX, point[0]); maxX = Math.Max(maxX, point[0]);
            minZ = Math.Min(minZ, point[1]); maxZ = Math.Max(maxZ, point[1]);
        }
        double midX = (minX + maxX) / 2, midZ = (minZ + maxZ) / 2;
        var span = Math.Max(Math.Max(maxX - minX, maxZ - minZ), 1) * Reach;

        var xs = new double[count + 3];
        var zs = new double[count + 3];
        for (var i = 0; i < count; i++) { xs[i] = points[i][0]; zs[i] = points[i][1]; }
        (xs[count], zs[count]) = (midX - span, midZ - span);
        (xs[count + 1], zs[count + 1]) = (midX + span, midZ - span);
        (xs[count + 2], zs[count + 2]) = (midX, midZ + span);

        var triangles = new List<Corner> { Corner.Of(count, count + 1, count + 2, xs, zs) };
        var seen = new HashSet<(double, double)>();
        var bad = new List<int>();
        var edges = new HashSet<(int From, int To)>();
        for (var point = 0; point < count; point++)
        {
            if (!seen.Add((xs[point], zs[point]))) continue;
            bad.Clear();
            for (var i = 0; i < triangles.Count; i++)
                if (triangles[i].Holds(xs[point], zs[point], xs, zs)) bad.Add(i);
            edges.Clear();
            foreach (var i in bad)
            {
                var triangle = triangles[i];
                edges.Add((triangle.A, triangle.B));
                edges.Add((triangle.B, triangle.C));
                edges.Add((triangle.C, triangle.A));
            }
            for (var i = bad.Count - 1; i >= 0; i--)
            {
                triangles[bad[i]] = triangles[^1];
                triangles.RemoveAt(triangles.Count - 1);
            }
            foreach (var (from, to) in edges)
                if (!edges.Contains((to, from))) triangles.Add(Corner.Of(from, to, point, xs, zs));
        }

        foreach (var triangle in triangles)
            if (triangle.A < count && triangle.B < count && triangle.C < count)
                result.Add((triangle.A, triangle.B, triangle.C));
        return result;
    }

    /// <summary>A counter-clockwise triangle with its circumcircle, for the quick test before the exact one.</summary>
    private readonly record struct Corner(int A, int B, int C, double CentreX, double CentreZ, double RadiusSquared)
    {
        public static Corner Of(int first, int second, int third, double[] xs, double[] zs)
        {
            if (Cross(first, second, third, xs, zs) < 0) (second, third) = (third, second);
            double ax = xs[first], az = zs[first];
            double bx = xs[second] - ax, bz = zs[second] - az, cx = xs[third] - ax, cz = zs[third] - az;
            var twice = 2 * (bx * cz - bz * cx);
            if (twice == 0) return new Corner(first, second, third, ax, az, double.PositiveInfinity);
            double bb = bx * bx + bz * bz, cc = cx * cx + cz * cz;
            var centreX = (cz * bb - bz * cc) / twice;
            var centreZ = (bx * cc - cx * bb) / twice;
            return new Corner(first, second, third, ax + centreX, az + centreZ, centreX * centreX + centreZ * centreZ);
        }

        /// <summary>Whether the point lies strictly inside the circumcircle.</summary>
        public bool Holds(double x, double z, double[] xs, double[] zs)
        {
            double dx = x - CentreX, dz = z - CentreZ;
            var distance = dx * dx + dz * dz;
            var slack = 1e-9 * (RadiusSquared + distance) + 1e-12;
            if (distance > RadiusSquared + slack) return false;
            if (distance < RadiusSquared - slack) return true;
            return InCircle(xs[A], zs[A], xs[B], zs[B], xs[C], zs[C], x, z) > 0;
        }
    }

    private static double Cross(int first, int second, int third, double[] xs, double[] zs)
        => (xs[second] - xs[first]) * (zs[third] - zs[first]) - (zs[second] - zs[first]) * (xs[third] - xs[first]);

    /// <summary>Positive when (x, z) is inside the circle through the counter-clockwise a, b, c.</summary>
    private static double InCircle(double ax, double az, double bx, double bz, double cx, double cz, double x, double z)
    {
        double adx = ax - x, adz = az - z, bdx = bx - x, bdz = bz - z, cdx = cx - x, cdz = cz - z;
        double ad = adx * adx + adz * adz, bd = bdx * bdx + bdz * bdz, cd = cdx * cdx + cdz * cdz;
        return adx * (bdz * cd - bd * cdz) - adz * (bdx * cd - bd * cdx) + ad * (bdx * cdz - bdz * cdx);
    }
}
