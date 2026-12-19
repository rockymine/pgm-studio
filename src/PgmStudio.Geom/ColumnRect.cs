namespace PgmStudio.Geom;

/// <summary>An axis-aligned rectangle of block columns, as a PGM <c>rectangle</c> is: unbounded in height,
/// min inclusive and max exclusive, so its columns are <c>MinX ≤ x &lt; MaxX</c> and <c>MinZ ≤ z &lt; MaxZ</c>
/// and at whole-block bounds its four numbers are the ones a <c>map.xml</c> states. <see cref="RegionSpan"/> is
/// what reduces a region's stated bounds to one.
///
/// <para>A <see cref="CellRect"/> has the same arithmetic on the plan's cell grid, several blocks to a cell, and
/// the conversion between the two is explicit, in <c>BoardVoids</c> and <c>BoardCompiler</c>.</para></summary>
public readonly record struct ColumnRect(int MinX, int MinZ, int MaxX, int MaxZ)
{
    public int Width => MaxX - MinX;
    public int Depth => MaxZ - MinZ;
    /// <summary>The span of its shorter side, in blocks.</summary>
    public int ShortSide => Math.Min(Width, Depth);
    /// <summary>The span of its longer side, in blocks.</summary>
    public int LongSide => Math.Max(Width, Depth);
    /// <summary>The last column on the x axis, one before <see cref="MaxX"/>.</summary>
    public int LastX => MaxX - 1;
    /// <summary>The last column on the z axis, one before <see cref="MaxZ"/>.</summary>
    public int LastZ => MaxZ - 1;
    public double CenterX => (MinX + MaxX) / 2.0;
    public double CenterZ => (MinZ + MaxZ) / 2.0;

    /// <summary>Its middle column, the lower of the two middle columns along a side of even span.</summary>
    public (int X, int Z) Centre => (MinX + (Width - 1) / 2, MinZ + (Depth - 1) / 2);

    /// <summary>Whether it holds no column.</summary>
    public bool IsEmpty => Width <= 0 || Depth <= 0;

    /// <summary>Whether the column at <paramref name="x"/>, <paramref name="z"/> lies inside.</summary>
    public bool Contains(int x, int z) => x >= MinX && x < MaxX && z >= MinZ && z < MaxZ;

    /// <summary>Whether the column lies inside.</summary>
    public bool Contains(Column column) => Contains(column.X, column.Z);

    /// <summary>The smallest rectangle holding both.</summary>
    public ColumnRect Around(ColumnRect other) =>
        IsEmpty ? other : other.IsEmpty ? this
            : new(Math.Min(MinX, other.MinX), Math.Min(MinZ, other.MinZ),
                  Math.Max(MaxX, other.MaxX), Math.Max(MaxZ, other.MaxZ));

    /// <summary>The columns from one corner block to the other, both held, the corners in either order.</summary>
    public static ColumnRect Between(int x1, int z1, int x2, int z2) =>
        new(Math.Min(x1, x2), Math.Min(z1, z2), Math.Max(x1, x2) + 1, Math.Max(z1, z2) + 1);

    /// <summary>The PGM rectangle whose blocks are exactly these columns.</summary>
    public PgmRectangle Region => new(MinX, MinZ, MaxX, MaxZ);

    /// <summary>Whether every column of <paramref name="inner"/> is one of these.</summary>
    public bool Holds(ColumnRect inner) =>
        inner.MinX >= MinX && inner.MinZ >= MinZ && inner.MaxX <= MaxX && inner.MaxZ <= MaxZ;

    /// <summary>The columns both hold, or null when they share none.</summary>
    public ColumnRect? Intersect(ColumnRect other)
    {
        var shared = new ColumnRect(Math.Max(MinX, other.MinX), Math.Max(MinZ, other.MinZ),
            Math.Min(MaxX, other.MaxX), Math.Min(MaxZ, other.MaxZ));
        return shared.IsEmpty ? null : shared;
    }

    /// <summary>The rectangle with <paramref name="margin"/> columns added on every side.</summary>
    public ColumnRect Grown(int margin) => new(MinX - margin, MinZ - margin, MaxX + margin, MaxZ + margin);

    /// <summary>The rectangle moved by <paramref name="dx"/> and <paramref name="dz"/>.</summary>
    public ColumnRect Shifted(int dx, int dz) => new(MinX + dx, MinZ + dz, MaxX + dx, MaxZ + dz);

    /// <summary>The blocks of this rect from <paramref name="minY"/> to <paramref name="maxY"/>, both included, as
    /// a <see cref="BlockCuboid"/>, which ends one past its last block.</summary>
    public BlockCuboid Box(int minY, int maxY) => BlockCuboid.FromLast(MinX, minY, MinZ, MaxX - 1, maxY, MaxZ - 1);

    /// <summary>The smallest rect holding every one of <paramref name="columns"/>, which must not be empty —
    /// the footprint a read of a world's columns is drawn over.</summary>
    public static ColumnRect Around(IEnumerable<(int X, int Z)> columns)
    {
        int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
        foreach (var (x, z) in columns)
        {
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
            minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z);
        }
        if (minX > maxX) throw new ArgumentException("no column to hold", nameof(columns));
        return new ColumnRect(minX, minZ, maxX + 1, maxZ + 1);
    }
}
