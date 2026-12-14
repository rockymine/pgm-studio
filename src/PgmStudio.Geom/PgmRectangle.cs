namespace PgmStudio.Geom;

/// <summary>
/// An axis-aligned footprint in world XZ with the bounds a PGM <c>rectangle</c> states: fractional, because a
/// spawn, a protection region and a wool room are placed on the half-block lattice a marker snaps to, and
/// written out as the region's <c>min</c> and <c>max</c> unchanged. PGM holds <c>[min, max)</c>, so
/// <see cref="RegionSpan"/> is what reduces one to the blocks it covers.
///
/// <para>Not <see cref="CellRect"/>: that is an origin and an extent on the plan's cell grid, several blocks to
/// a cell, and this is a bound pair in world blocks.</para>
/// </summary>
/// <param name="MinX">Lower bound on the x axis.</param>
/// <param name="MinZ">Lower bound on the z axis.</param>
/// <param name="MaxX">Upper bound on the x axis; at whole blocks one past the last block.</param>
/// <param name="MaxZ">Upper bound on the z axis; at whole blocks one past the last block.</param>
public readonly record struct PgmRectangle(double MinX, double MinZ, double MaxX, double MaxZ)
{
    /// <summary>Whether the point lies on or inside the footprint, both edges included, as PGM's region holds
    /// it. A block is tested at its centre with <see cref="RegionSpan.HoldsBlock(PgmRectangle, int, int)"/>.</summary>
    public bool Covers(double x, double z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;

    /// <summary>Whether <paramref name="inner"/>'s bounds lie within these, edges included.</summary>
    public bool Holds(PgmRectangle inner) =>
        inner.MinX >= MinX && inner.MaxX <= MaxX && inner.MinZ >= MinZ && inner.MaxZ <= MaxZ;

    /// <summary>The bounds between two corners given in either order.</summary>
    public static PgmRectangle Spanning(double x1, double z1, double x2, double z2) =>
        new(Math.Min(x1, x2), Math.Min(z1, z2), Math.Max(x1, x2), Math.Max(z1, z2));

    /// <summary>The bounds round every rectangle of <paramref name="region"/>; the region must not be empty. The
    /// blocks they hold are <see cref="RegionSpan.Around"/>'s.</summary>
    public static PgmRectangle Around(IEnumerable<PgmRectangle> region)
    {
        PgmRectangle? bounds = null;
        foreach (var rect in region) bounds = bounds is { } held ? held.Around(rect) : rect;
        return bounds ?? throw new ArgumentException("no rectangle to hold", nameof(region));
    }

    /// <summary>The bounds round every point of <paramref name="points"/>, which must not be empty.</summary>
    public static PgmRectangle Around(IEnumerable<(double X, double Z)> points)
    {
        double minX = double.PositiveInfinity, minZ = double.PositiveInfinity;
        double maxX = double.NegativeInfinity, maxZ = double.NegativeInfinity;
        foreach (var (x, z) in points)
        {
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
            minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z);
        }
        if (minX > maxX) throw new ArgumentException("no point to hold", nameof(points));
        return new PgmRectangle(minX, minZ, maxX, maxZ);
    }

    /// <summary>The bounds round every <c>[x, z]</c> point of <paramref name="points"/>, which must not be
    /// empty.</summary>
    public static PgmRectangle Around(IEnumerable<double[]> points) => Around(points.Select(point => (point[0], point[1])));

    /// <summary>The smallest bounds holding both.</summary>
    public PgmRectangle Around(PgmRectangle other) =>
        new(Math.Min(MinX, other.MinX), Math.Min(MinZ, other.MinZ), Math.Max(MaxX, other.MaxX), Math.Max(MaxZ, other.MaxZ));

    /// <summary>The bounds with <paramref name="margin"/> added on every side.</summary>
    public PgmRectangle Grown(double margin) => new(MinX - margin, MinZ - margin, MaxX + margin, MaxZ + margin);

    /// <summary>The bounds moved by <paramref name="dx"/> and <paramref name="dz"/>.</summary>
    public PgmRectangle Shifted(double dx, double dz) => new(MinX + dx, MinZ + dz, MaxX + dx, MaxZ + dz);

    /// <summary>The bounds rounded to whole numbers, as an orbit image is stored.</summary>
    public PgmRectangle Rounded() => new(Math.Round(MinX), Math.Round(MinZ), Math.Round(MaxX), Math.Round(MaxZ));
}
