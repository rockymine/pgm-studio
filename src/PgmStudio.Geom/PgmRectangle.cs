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

    /// <summary>Whether the two footprints touch or share ground, inclusive on both edges like
    /// <see cref="Covers"/>.</summary>
    public bool Overlaps(PgmRectangle other) =>
        MinX <= other.MaxX && other.MinX <= MaxX && MinZ <= other.MaxZ && other.MinZ <= MaxZ;
}
