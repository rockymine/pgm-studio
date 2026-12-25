namespace PgmStudio.Geom;

/// <summary>
/// Offset a centerline polyline into a closed strip outline — the boundary you get by stroking a path with a
/// width, the "points around a spline" step. Named for the shape it emits (a ribbon following a path); it is
/// pure geometry, not a map-layout role. Pure (no deps) so the generators and any preview share the exact
/// offsets. A straight centerline gives a rectangle ring; a bent or smoothed one (smooth a sparse control
/// polyline first with <see cref="CatmullRom.Spline"/>) gives a true, non-rectangular strip that stays
/// ~<c>width</c> wide through its turns.
/// </summary>
public static class Ribbon
{
    /// <summary>The closed ring half a width either side of a line; empty under two points.</summary>
    public static List<double[]> Uniform(IReadOnlyList<double[]> centreline, double width)
    {
        var n = centreline.Count;
        if (n < 2) return [];
        var half = width / 2.0;
        var left = new List<double[]>(n);
        var right = new List<double[]>(n);
        for (var i = 0; i < n; i++)
        {
            var (nx, nz) = VertexNormal(centreline, i);
            var p = centreline[i];
            left.Add([p[0] + nx * half, p[1] + nz * half]);
            right.Add([p[0] - nx * half, p[1] - nz * half]);
        }
        right.Reverse();
        left.AddRange(right);
        return left;
    }

    /// <summary>The closed ring with its own offset at each point and side; empty where counts differ.</summary>
    public static List<double[]> Varied(IReadOnlyList<double[]> centreline, IReadOnlyList<double> leftOffset, IReadOnlyList<double> rightOffset)
    {
        var n = centreline.Count;
        if (n < 2 || leftOffset.Count != n || rightOffset.Count != n) return [];
        var left = new List<double[]>(n);
        var right = new List<double[]>(n);
        for (var i = 0; i < n; i++)
        {
            var (nx, nz) = VertexNormal(centreline, i);
            var p = centreline[i];
            left.Add([p[0] + nx * leftOffset[i], p[1] + nz * leftOffset[i]]);
            right.Add([p[0] - nx * rightOffset[i], p[1] - nz * rightOffset[i]]);
        }
        right.Reverse();
        left.AddRange(right);
        return left;
    }

    // Averaged left-hand unit normal at centerline vertex i.
    private static (double Nx, double Nz) VertexNormal(IReadOnlyList<double[]> c, int i)
    {
        var n = c.Count;
        if (i == 0) return Normal(c[0], c[1]);
        if (i == n - 1) return Normal(c[i - 1], c[i]);
        var (ax, az) = Normal(c[i - 1], c[i]);
        var (bx, bz) = Normal(c[i], c[i + 1]);
        double mx = ax + bx, mz = az + bz;
        var len = Math.Sqrt(mx * mx + mz * mz);
        return len < 1e-9 ? (ax, az) : (mx / len, mz / len);
    }

    // Left-hand unit normal of the tangent a→b.
    private static (double Nx, double Nz) Normal(double[] a, double[] b)
    {
        double tx = b[0] - a[0], tz = b[1] - a[1];
        var len = Math.Sqrt(tx * tx + tz * tz);
        return len < 1e-9 ? (0, 0) : (-tz / len, tx / len);
    }
}
