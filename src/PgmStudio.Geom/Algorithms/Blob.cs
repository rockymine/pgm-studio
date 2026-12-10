namespace PgmStudio.Geom.Algorithms;

/// <summary>One lobe of a blob: an axis-aligned ellipsoid centred on <paramref name="Center"/> with the three
/// semi-axes <paramref name="Radii"/>.</summary>
public readonly record struct BlobLobe(Vec3 Center, Vec3 Radii);

/// <summary>
/// The soft volume behind a cloud: one or more ellipsoids, tested point by point. A lobe stays a <em>test</em>
/// rather than a list of cells because every caller wants a different grid: a cloud resolves ownership against its
/// neighbours first, and a preview rasterises a section.
/// </summary>
public static class Blob
{
    /// <summary>Whether a point is inside a lobe.</summary>
    public static bool Contains(in BlobLobe lobe, Vec3 point) => Quadric(lobe, point) <= 1;

    /// <summary>How far out a point stands in a lobe's own unit: 0 at the centre, 1 on the surface, more outside
    /// it.</summary>
    public static double Quadric(in BlobLobe lobe, Vec3 point)
    {
        var d = point - lobe.Center;
        return Sq(d.X / Math.Max(0.01, lobe.Radii.X))
             + Sq(d.Y / Math.Max(0.01, lobe.Radii.Y))
             + Sq(d.Z / Math.Max(0.01, lobe.Radii.Z));
    }

    /// <summary>Whether a point is inside any lobe of a blob.</summary>
    public static bool Contains(IReadOnlyList<BlobLobe> lobes, Vec3 point)
    {
        for (var i = 0; i < lobes.Count; i++)
            if (Contains(lobes[i], point)) return true;
        return false;
    }

    /// <summary>The block range a blob can touch, so a caller loops that instead of a guess.</summary>
    public static (Vec3 Min, Vec3 Max) Bounds(IReadOnlyList<BlobLobe> lobes)
    {
        if (lobes.Count == 0) return (default, default);
        Vec3 min = new(double.MaxValue, double.MaxValue, double.MaxValue);
        Vec3 max = new(double.MinValue, double.MinValue, double.MinValue);
        foreach (var lobe in lobes)
        {
            min = new Vec3(Math.Min(min.X, lobe.Center.X - lobe.Radii.X), Math.Min(min.Y, lobe.Center.Y - lobe.Radii.Y),
                           Math.Min(min.Z, lobe.Center.Z - lobe.Radii.Z));
            max = new Vec3(Math.Max(max.X, lobe.Center.X + lobe.Radii.X), Math.Max(max.Y, lobe.Center.Y + lobe.Radii.Y),
                           Math.Max(max.Z, lobe.Center.Z + lobe.Radii.Z));
        }
        return (min, max);
    }

    private static double Sq(double v) => v * v;
}
