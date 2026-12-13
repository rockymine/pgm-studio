namespace PgmStudio.Geom;

/// <summary>
/// The blocks a PGM region's bounds hold, on one axis or over a <see cref="PgmRectangle"/>. PGM puts the two corners in
/// order and holds a point inside when <c>min ≤ p ≤ max</c>, so a block is inside when its centre is: a span
/// covers blocks <c>⌈min − ½⌉</c> through <c>⌊max − ½⌋</c>, which at integer bounds is <c>min</c> through
/// <c>max − 1</c>. The rule is <c>docs/pgm/new-map-authoring.md</c> §4.
/// </summary>
public static class RegionSpan
{
    /// <summary>The first and last block between two bounds, in either order; empty when
    /// <c>Last &lt; First</c>.</summary>
    public static (int First, int Last) Blocks(double corner, double other)
    {
        var (min, max) = Ordered(corner, other);
        return ((int)Math.Ceiling(min - 0.5), (int)Math.Floor(max - 0.5));
    }

    /// <summary>Whether a point lies inside the bounds: on or between the two, both edges included.</summary>
    public static bool HoldsPoint(double corner, double other, double point)
    {
        var (min, max) = Ordered(corner, other);
        return min <= point && point <= max;
    }

    /// <summary>Whether the block at <paramref name="block"/> is inside the bounds, tested at its centre.</summary>
    public static bool HoldsBlock(double corner, double other, int block) => HoldsPoint(corner, other, block + 0.5);

    /// <summary>The blocks a rectangle holds, max exclusive.</summary>
    public static ColumnRect Blocks(PgmRectangle rect)
    {
        var (firstX, lastX) = Blocks(rect.MinX, rect.MaxX);
        var (firstZ, lastZ) = Blocks(rect.MinZ, rect.MaxZ);
        return new ColumnRect(firstX, firstZ, lastX + 1, lastZ + 1);
    }

    /// <summary>The blocks round every rectangle of a region, max exclusive; the region must not be empty.</summary>
    public static ColumnRect Around(IReadOnlyList<PgmRectangle> region)
    {
        var blocks = region.Select(Blocks).ToList();
        return new ColumnRect(blocks.Min(rect => rect.MinX), blocks.Min(rect => rect.MinZ),
                             blocks.Max(rect => rect.MaxX), blocks.Max(rect => rect.MaxZ));
    }

    /// <summary>Every block column a rectangle holds.</summary>
    public static IEnumerable<(int X, int Z)> Cells(PgmRectangle rect)
    {
        var blocks = Blocks(rect);
        for (var x = blocks.MinX; x < blocks.MaxX; x++)
            for (var z = blocks.MinZ; z < blocks.MaxZ; z++)
                yield return (x, z);
    }

    /// <summary>Every block column the rectangles of a region hold, as one set: the way a PGM region becomes
    /// <see cref="Geom.Columns"/>.</summary>
    public static Columns Columns(IEnumerable<PgmRectangle> region) =>
        region.Select(rect => Geom.Columns.Of(Blocks(rect))).Aggregate(Geom.Columns.Empty, (all, rect) => all.Union(rect));

    /// <summary>Whether the block column at <paramref name="x"/>, <paramref name="z"/> is inside a rectangle.</summary>
    public static bool HoldsBlock(PgmRectangle rect, int x, int z) =>
        HoldsBlock(rect.MinX, rect.MaxX, x) && HoldsBlock(rect.MinZ, rect.MaxZ, z);

    private static (double Min, double Max) Ordered(double corner, double other) =>
        (Math.Min(corner, other), Math.Max(corner, other));
}
