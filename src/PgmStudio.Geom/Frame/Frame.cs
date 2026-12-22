namespace PgmStudio.Geom;

/// <summary>A local coordinate system on the map: the column its origin lands on, and how it is turned about that column.</summary>
/// <param name="Origin">The map column local column 0, 0 lands on.</param>
/// <param name="Turn">How the local axes are turned about the origin column's centre.</param>
public readonly record struct Frame(Column Origin, Turn Turn = Turn.None)
{
    /// <summary>The frame of a side: local x runs along it from its low end, local z out of the rectangle.</summary>
    public static Frame OfSide(ColumnRect rect, Side side) => side switch
    {
        Side.North => new(new Column(rect.MinX, rect.MinZ - 1), Turn.FlipZ),
        Side.South => new(new Column(rect.MinX, rect.MaxZ)),
        Side.West => new(new Column(rect.MinX - 1, rect.MinZ), Turn.Clockwise),
        _ => new(new Column(rect.MaxX, rect.MinZ), Turn.Transpose),
    };

    /// <summary>The frame of a symmetry about column 0, 0: local x runs across its axis, local z away from it.</summary>
    public static Frame OfFold(FoldMode mode) => OfSide(default, mode == FoldMode.MirrorX ? Side.West : Side.South);

    /// <summary>Where a local column lands on the map.</summary>
    public Column ToMap(Column local)
    {
        var (dx, dz) = Turn.Direction(local.X, local.Z);
        return Origin.Shifted(dx, dz);
    }

    /// <summary>Where a local point lands on the map.</summary>
    public (double X, double Z) ToMap(double x, double z)
    {
        var (turnedX, turnedZ) = Turn.About(x, z, 0.5, 0.5);
        return (Origin.X + turnedX, Origin.Z + turnedZ);
    }

    /// <summary>Where a local rectangle lands on the map, as many columns as it holds.</summary>
    public ColumnRect ToMap(ColumnRect local)
    {
        var (fromX, fromZ) = ToMap((double)local.MinX, local.MinZ);
        var (toX, toZ) = ToMap((double)local.MaxX, local.MaxZ);
        return new ColumnRect((int)Math.Min(fromX, toX), (int)Math.Min(fromZ, toZ),
            (int)Math.Max(fromX, toX), (int)Math.Max(fromZ, toZ));
    }

    /// <summary>The local column a map column is.</summary>
    public Column ToLocal(Column map) => Inverse().ToMap(map);

    /// <summary>The local point a map point is.</summary>
    public (double X, double Z) ToLocal(double x, double z) => Inverse().ToMap(x, z);

    /// <summary>The local rectangle a map rectangle is.</summary>
    public ColumnRect ToLocal(ColumnRect map) => Inverse().ToMap(map);

    /// <summary>The single frame that equals going through this frame first and <paramref name="outer"/> second.</summary>
    public Frame Then(Frame outer) => new(outer.ToMap(Origin), Turn.Then(outer.Turn));

    /// <summary>The frame that undoes this one.</summary>
    public Frame Inverse()
    {
        var back = Turn.Inverse();
        var (dx, dz) = back.Direction(-Origin.X, -Origin.Z);
        return new Frame(new Column(dx, dz), back);
    }
}
