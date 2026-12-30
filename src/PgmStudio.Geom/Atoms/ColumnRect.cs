namespace PgmStudio.Geom;

/// <summary>A rectangle of full-height columns, min inclusive and max exclusive, as PGM reads a rectangle.</summary>
public readonly record struct ColumnRect(int MinX, int MinZ, int MaxX, int MaxZ)
{
    public int Width => MaxX - MinX;
    public int Depth => MaxZ - MinZ;

    /// <summary>The rect from its min corner and its size along x and z.</summary>
    public static ColumnRect FromSize(int minX, int minZ, int width, int depth) => new(minX, minZ, minX + width, minZ + depth);

    /// <summary>The columns a square of side <paramref name="width"/> centred on a point overlaps.</summary>
    public static ColumnRect Overlapped(double x, double z, double width) => FromLast(Column.AxisHolding(x - width / 2),
        Column.AxisHolding(z - width / 2), Column.AxisHolding(x + width / 2), Column.AxisHolding(z + width / 2));

    /// <summary>The rect from its first and last column on each axis.</summary>
    public static ColumnRect FromLast(int minX, int minZ, int lastX, int lastZ) => new(minX, minZ, lastX + 1, lastZ + 1);

    /// <summary>The rect with every bound multiplied by <paramref name="factor"/>, as cells become blocks.</summary>
    public ColumnRect Scaled(int factor) => new(MinX * factor, MinZ * factor, MaxX * factor, MaxZ * factor);

    /// <summary>How many columns it holds.</summary>
    public int Area => Width * Depth;

    /// <summary>The span of its shorter side, in blocks.</summary>
    public int ShortSide => Math.Min(Width, Depth);
    /// <summary>The span of its longer side, in blocks.</summary>
    public int LongSide => Math.Max(Width, Depth);
    /// <summary>The last column on the x axis, one before <see cref="MaxX"/>.</summary>
    public int LastX => MaxX - 1;
    /// <summary>The last column on the z axis, one before <see cref="MaxZ"/>.</summary>
    public int LastZ => MaxZ - 1;
    public double CentreX => (MinX + MaxX) / 2.0;
    public double CentreZ => (MinZ + MaxZ) / 2.0;

    /// <summary>Its middle column, the lower of the two middle columns along a side of even span.</summary>
    public Column Centre => (MinX + (Width - 1) / 2, MinZ + (Depth - 1) / 2);

    /// <summary>The rectangle of that size in its middle, the lower middle where two are as near.</summary>
    public ColumnRect Middle(int width, int depth) => FromSize(MinX + (Width - width) / 2, MinZ + (Depth - depth) / 2, width, depth);

    /// <summary>Whether it holds no column.</summary>
    public bool IsEmpty => Width <= 0 || Depth <= 0;

    /// <summary>Whether the column at <paramref name="x"/>, <paramref name="z"/> lies inside.</summary>
    public bool Contains(int x, int z) => x >= MinX && x < MaxX && z >= MinZ && z < MaxZ;

    /// <summary>Whether the column lies inside.</summary>
    public bool Contains(Column column) => Contains(column.X, column.Z);

    /// <summary>How many columns in from <paramref name="side"/> the column lies: 0 on the row along that side, negative outside it.</summary>
    public int InFrom(Side side, Column column) => side switch
    {
        Side.North => column.Z - MinZ,
        Side.South => LastZ - column.Z,
        Side.West => column.X - MinX,
        _ => LastX - column.X,
    };

    /// <summary>The place of a column it holds, counted row by row from the low corner, x first.</summary>
    public int IndexOf(Column column) => (column.Z - MinZ) * Width + (column.X - MinX);

    /// <summary>The column at a place counted as <see cref="IndexOf"/> counts it.</summary>
    public Column At(int index) => new(MinX + index % Width, MinZ + index / Width);

    /// <summary>Every column it holds, row by row.</summary>
    public IEnumerable<Column> Cells()
    {
        for (var z = MinZ; z < MaxZ; z++)
            for (var x = MinX; x < MaxX; x++)
                yield return new Column(x, z);
    }

    /// <summary>Every column it holds, one line along z after the other.</summary>
    public IEnumerable<Column> CellsAlongZ()
    {
        for (var x = MinX; x < MaxX; x++)
            for (var z = MinZ; z < MaxZ; z++)
                yield return new Column(x, z);
    }

    /// <summary>Its rows cut into the longest stretches of one value, left out where a column has none.</summary>
    public IEnumerable<(ColumnRect Stretch, TValue Value)> Stretches<TValue>(Func<Column, TValue?> valueOf) where TValue : class
    {
        for (var z = MinZ; z < MaxZ; z++)
        {
            var from = MinX;
            TValue? held = null;
            for (var x = MinX; x <= MaxX; x++)
            {
                var value = x < MaxX ? valueOf(new Column(x, z)) : null;
                if (x < MaxX && Equals(value, held)) continue;
                if (held is not null) yield return (new ColumnRect(from, z, x, z + 1), held);
                (from, held) = (x, value);
            }
        }
    }

    /// <summary>The first and last clear column on the way to <paramref name="other"/>, or null where the two touch or overlap.</summary>
    public (Column First, Column Last)? ClearTo(ColumnRect other)
    {
        if (X.Shared(other.X) >= 0 && Z.Shared(other.Z) >= 0) return null;
        var (firstX, lastX) = Between(X, other.X, Centre.X, other.Centre.X);
        var (firstZ, lastZ) = Between(Z, other.Z, Centre.Z, other.Centre.Z);
        return (new Column(firstX, firstZ), new Column(lastX, lastZ));

        static (int First, int Last) Between(Span from, Span to, int fromMiddle, int toMiddle) =>
            from.Max < to.Min ? (from.Max, to.Min - 1)
            : to.Max < from.Min ? (from.Min - 1, to.Max)
            : (Math.Clamp(toMiddle, from.Min, from.Last), Math.Clamp(fromMiddle, to.Min, to.Last));
    }

    /// <summary>The smallest rectangle holding both.</summary>
    public ColumnRect Around(ColumnRect other) =>
        IsEmpty ? other : other.IsEmpty ? this
            : new(Math.Min(MinX, other.MinX), Math.Min(MinZ, other.MinZ),
                  Math.Max(MaxX, other.MaxX), Math.Max(MaxZ, other.MaxZ));

    /// <summary>The columns both hold, or null when they share none.</summary>
    public ColumnRect? Intersect(ColumnRect other)
    {
        var shared = new ColumnRect(Math.Max(MinX, other.MinX), Math.Max(MinZ, other.MinZ),
            Math.Min(MaxX, other.MaxX), Math.Min(MaxZ, other.MaxZ));
        return shared.IsEmpty ? null : shared;
    }

    /// <summary>The rectangle with <paramref name="margin"/> columns added on every side.</summary>
    public ColumnRect Grown(int margin) => new(MinX - margin, MinZ - margin, MaxX + margin, MaxZ + margin);

    /// <summary>The columns between two rectangles that face each other, over the run both sides share, or null.</summary>
    public ColumnRect? Between(ColumnRect other)
    {
        foreach (var side in Sides.All)
        {
            var gap = side.Positive() ? other.Across(side).Min - Across(side).Max : Across(side).Min - other.Across(side).Max;
            if (gap > 0) return Strip(side, gap).Intersect(other.Strip(side.Opposite(), gap));
        }
        return null;
    }

    /// <summary>The side of a square of that <paramref name="area"/>.</summary>
    public static double SquareSide(double area) => Math.Sqrt(area);

    /// <summary>The rectangle with <paramref name="margin"/> columns added beyond one side, or taken off it for a negative margin.</summary>
    public ColumnRect Grown(Side side, int margin) => side switch
    {
        Side.North => this with { MinZ = MinZ - margin },
        Side.South => this with { MaxZ = MaxZ + margin },
        Side.West => this with { MinX = MinX - margin },
        _ => this with { MaxX = MaxX + margin },
    };

    /// <summary>The fewest columns between <paramref name="inner"/> and any side, negative where it reaches past one.</summary>
    public int MarginRound(ColumnRect inner) =>
        Math.Min(Math.Min(inner.MinX - MinX, MaxX - inner.MaxX), Math.Min(inner.MinZ - MinZ, MaxZ - inner.MaxZ));

    /// <summary>The run of columns it covers along x.</summary>
    public Span X => new(MinX, MaxX);

    /// <summary>The run of columns it covers along z.</summary>
    public Span Z => new(MinZ, MaxZ);

    /// <summary>The run its <paramref name="side"/> runs over: x for north and south, z for west and east.</summary>
    public Span Along(Side side) => side.AlongX() ? X : Z;

    /// <summary>The run that crosses its <paramref name="side"/>: z for north and south, x for west and east.</summary>
    public Span Across(Side side) => side.AlongX() ? Z : X;

    /// <summary>The <paramref name="depth"/> rows just outside <paramref name="side"/>, or just inside for a negative depth.</summary>
    public ColumnRect Strip(Side side, int depth)
    {
        var across = Across(side);
        var (low, high) = (side.Positive(), depth > 0) switch
        {
            (true, true) => (across.Max, across.Max + depth),
            (true, false) => (across.Max + depth, across.Max),
            (false, true) => (across.Min - depth, across.Min),
            (false, false) => (across.Min, across.Min - depth),
        };
        return side.AlongX() ? new(MinX, low, MaxX, high) : new(low, MinZ, high, MaxZ);
    }

    /// <summary>The rectangle moved by <paramref name="dx"/> and <paramref name="dz"/>.</summary>
    public ColumnRect Shifted(int dx, int dz) => new(MinX + dx, MinZ + dz, MaxX + dx, MaxZ + dz);

    /// <summary>The blocks of this rect from <paramref name="minY"/> to <paramref name="maxY"/>, both included, as
    /// a <see cref="BlockCuboid"/>, which ends one past its last block.</summary>
    public BlockCuboid Box(int minY, int maxY) => BlockCuboid.FromLast(MinX, minY, MinZ, MaxX - 1, maxY, MaxZ - 1);

    /// <summary>The smallest rect holding every one of <paramref name="columns"/>, which hold at least one.</summary>
    public static ColumnRect Around(IEnumerable<Column> columns)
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
