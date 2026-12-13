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

    /// <summary>The bounds round every rectangle of <paramref name="region"/>; the region must not be empty. The
    /// blocks they hold are <see cref="RegionSpan.Around"/>'s.</summary>
    public static PgmRectangle Around(IReadOnlyCollection<PgmRectangle> region) =>
        new(region.Min(rect => rect.MinX), region.Min(rect => rect.MinZ),
            region.Max(rect => rect.MaxX), region.Max(rect => rect.MaxZ));

    /// <summary>The bounds rounded to whole numbers, as an orbit image is stored.</summary>
    public PgmRectangle Rounded() => new(Math.Round(MinX), Math.Round(MinZ), Math.Round(MaxX), Math.Round(MaxZ));
}
