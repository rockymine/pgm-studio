namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// The Delaunay triangulation of a set of <c>[x, z]</c> points, by Bowyer–Watson insertion: each point in turn
/// removes the triangles whose circumcircle holds it and fans the hole it leaves to itself. The triangles are
/// index triples into the points, counter-clockwise, in the shape <see cref="Triangulation.Interpolate"/> and
/// <see cref="Triangulation.Raster"/> read heights over. A point equal to an earlier one is left out; fewer than
/// three points, or all of them on one line, answer no triangle. Points on one circle, such as the corners of a square,
/// are joined by the diagonal whose ends are nearest in height, then by the higher, then by the shorter one.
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

        var (minX, minZ, maxX, maxZ) = Rectangle.Around(points.Select(point => (point[0], point[1])));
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
        return Settled(result, points);
    }

    private static List<(int A, int B, int C)> Settled(List<(int A, int B, int C)> triangles, IReadOnlyList<double[]> points)
    {
        var beside = new Dictionary<(int From, int To), int>();
        foreach (var (at, (a, b, c)) in triangles.Index())
            (beside[(a, b)], beside[(b, c)], beside[(c, a)]) = (at, at, at);
        var settled = new List<(int A, int B, int C)>(triangles.Count);
        var visited = new bool[triangles.Count];
        for (var first = 0; first < triangles.Count; first++)
        {
            if (visited[first]) continue;
            visited[first] = true;
            var corners = new List<int> { triangles[first].A, triangles[first].B, triangles[first].C };
            for (var at = 0; at < corners.Count; at++)
            {
                var (from, to) = (corners[at], corners[(at + 1) % corners.Count]);
                if (!beside.TryGetValue((to, from), out var next) || visited[next]) continue;
                var (a, b, c) = triangles[next];
                var across = a != from && a != to ? a : b != from && b != to ? b : c;
                if (!OnOneCircle(triangles[first], across, points)) continue;
                visited[next] = true;
                corners.Insert(at + 1, across);
                at--;
            }
            if (corners.Count == 3) settled.Add(triangles[first]);
            else settled.AddRange(Joined(corners, points));
        }
        return settled;
    }

    private static bool OnOneCircle((int A, int B, int C) triangle, int point, IReadOnlyList<double[]> points)
    {
        var (a, b, c, d) = (points[triangle.A], points[triangle.B], points[triangle.C], points[point]);
        return Math.Abs(InCircle(a[0], a[1], b[0], b[1], c[0], c[1], d[0], d[1])) <= Tie(a[0], a[1], b[0], b[1], c[0], c[1], d[0], d[1]);
    }

    private static double Tie(double ax, double az, double bx, double bz, double cx, double cz, double x, double z)
    {
        double Away(double fromX, double fromZ) => (fromX - x) * (fromX - x) + (fromZ - z) * (fromZ - z);
        var size = Math.Max(Away(ax, az), Math.Max(Away(bx, bz), Away(cx, cz)));
        return 1e-10 * size * size;
    }

    private static List<(int A, int B, int C)> Joined(List<int> corners, IReadOnlyList<double[]> points)
    {
        var count = corners.Count;
        double Height(int corner) => points[corners[corner]] is { Length: > 2 } point ? point[2] : 0;
        var chords = new List<(int From, int To, (double, double, double, double, double) Rank)>();
        for (var from = 0; from < count; from++)
            for (var to = from + 2; to < count; to++)
            {
                if (from == 0 && to == count - 1) continue;
                double dx = points[corners[to]][0] - points[corners[from]][0], dz = points[corners[to]][1] - points[corners[from]][1];
                var turned = dx < -Same || Math.Abs(dx) <= Same && dz < 0 ? -1 : 1;
                chords.Add((from, to, (Even(Math.Abs(Height(from) - Height(to))), Even(-Height(from) - Height(to)), Even(dx * dx + dz * dz),
                    Even(turned * dx), Even(turned * dz))));
            }
        var kept = new HashSet<(int From, int To)>();
        foreach (var (from, to, _) in chords.OrderBy(chord => chord.Rank))
            if (!kept.Any(held => Between(held.From, from, to) != Between(held.To, from, to)
                                  && held.From != from && held.From != to && held.To != from && held.To != to))
                kept.Add((from, to));
        bool Linked(int from, int to) => to == from + 1 || from == 0 && to == count - 1 || kept.Contains((from, to));
        var joined = new List<(int A, int B, int C)>();
        for (var a = 0; a < count; a++)
            for (var b = a + 1; b < count; b++)
                for (var c = b + 1; c < count; c++)
                    if (Linked(a, b) && Linked(b, c) && Linked(a, c)) joined.Add((corners[a], corners[b], corners[c]));
        return joined;
    }

    private const double Same = 1e-6;

    private static double Even(double value) => Math.Round(value / Same);

    private static bool Between(int corner, int from, int to) => corner > from && corner < to;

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
            var inside = InCircle(xs[A], zs[A], xs[B], zs[B], xs[C], zs[C], x, z);
            return inside > 0 && (Math.Max(A, Math.Max(B, C)) >= xs.Length - 3 || inside > Tie(xs[A], zs[A], xs[B], zs[B], xs[C], zs[C], x, z));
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
