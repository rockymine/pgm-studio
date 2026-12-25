namespace PgmStudio.Geom;

/// <summary>The blocks a PGM region's bounds hold: a block is inside when its centre is (docs/pgm/new-map-authoring.md §4).</summary>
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
    public static ColumnRect Blocks(Rectangle rect)
    {
        var (firstX, lastX) = Blocks(rect.MinX, rect.MaxX);
        var (firstZ, lastZ) = Blocks(rect.MinZ, rect.MaxZ);
        return new ColumnRect(firstX, firstZ, lastX + 1, lastZ + 1);
    }

    /// <summary>Every block column a rectangle holds.</summary>
    public static IEnumerable<Column> Cells(Rectangle rect)
    {
        var blocks = Blocks(rect);
        for (var x = blocks.MinX; x < blocks.MaxX; x++)
            for (var z = blocks.MinZ; z < blocks.MaxZ; z++)
                yield return (x, z);
    }

    /// <summary>Whether a block column is inside a rectangle, tested at its centre.</summary>
    public static bool Contains(Rectangle rect, Column column) =>
        HoldsBlock(rect.MinX, rect.MaxX, column.X) && HoldsBlock(rect.MinZ, rect.MaxZ, column.Z);

    private static (double Min, double Max) Ordered(double corner, double other) =>
        (Math.Min(corner, other), Math.Max(corner, other));
}
