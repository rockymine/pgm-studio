namespace PgmStudio.Geom;

/// <summary>One block column of the world: every block at <see cref="X"/>, <see cref="Z"/>, whatever its height.</summary>
/// <param name="X">The column's block on the x axis.</param>
/// <param name="Z">The column's block on the z axis.</param>
public readonly record struct Column(int X, int Z) : IComparable<Column>
{
    /// <summary>The four columns that share an edge with this one.</summary>
    public IEnumerable<Column> Beside(Neighbours neighbours = Neighbours.Four)
    {
        foreach (var (dx, dz) in Steps(neighbours)) yield return new Column(X + dx, Z + dz);
    }

    /// <summary>The column holding a point, the block PGM reads a location as standing in.</summary>
    public static Column Holding(double x, double z) => new(AxisHolding(x), AxisHolding(z));

    /// <summary>The cell holding a point, cells being <paramref name="size"/> blocks across.</summary>
    public static Column CellHolding(double x, double z, int size) => Holding(x / size, z / size);

    /// <summary>The lowest block of this cell, cells being <paramref name="size"/> blocks across.</summary>
    public Column FirstBlock(int size) => new(X * size, Z * size);

    /// <summary>The point in blocks of a point in cells, cells being <paramref name="size"/> blocks across.</summary>
    public static (double X, double Z) InBlocks(double x, double z, int size) => (x * size, z * size);

    /// <summary>The block holding a point of world space: the column holding it, at the course holding its height.</summary>
    public static BlockPlace BlockHolding(double x, double y, double z) =>
        (AxisHolding(x), AxisHolding(y), AxisHolding(z));

    /// <summary>The block on one axis whose span from its corner to one past it holds <paramref name="at"/>.</summary>
    public static int AxisHolding(double at) => (int)Math.Floor(at);

    /// <summary>The whole course nearest a height, a half going up.</summary>
    public static int CourseNearest(double height) => (int)Math.Floor(height + 0.5);

    /// <summary>The nearest point on the half block grid of edges and middles, a tie going away from zero.</summary>
    public static (double X, double Z) OnHalves(double x, double z)
    {
        static double Half(double at) => Math.Round(at * 2, MidpointRounding.AwayFromZero) / 2;
        return (Half(x), Half(z));
    }

    /// <summary>The point at the middle of the column, where a test of the column is taken.</summary>
    public double[] Centre => [X + 0.5, Z + 0.5];

    /// <summary>The point at the middle of the column at <paramref name="height"/>.</summary>
    public Vec3 At(double height) => new(X + 0.5, height, Z + 0.5);

    /// <summary>The square of columns at most <paramref name="steps"/> steps from this one, diagonal steps allowed.</summary>
    public ColumnRect Within(int steps) => ColumnRect.FromSize(X, Z, 1, 1).Grown(steps);

    /// <summary>The move from this column to <paramref name="other"/>, as <see cref="Shifted"/> takes it.</summary>
    public (int Dx, int Dz) OffsetTo(Column other) => (other.X - X, other.Z - Z);

    /// <summary>The columns a straight line to the middle of <paramref name="other"/> passes, read three times a step, both ends left out.</summary>
    public IReadOnlyList<Column> PassedTo(Column other)
    {
        var (from, (dx, dz), reads) = (this, OffsetTo(other), StepsTo(other) * 3);
        return
        [
            .. Enumerable.Range(1, Math.Max(0, reads - 1))
                .Select(read => from.Shifted((int)Math.Round(dx * read / (double)reads), (int)Math.Round(dz * read / (double)reads)))
                .Where(column => column != from && column != other).Distinct(),
        ];
    }

    /// <summary>This column moved by <paramref name="dx"/> and <paramref name="dz"/>.</summary>
    public Column Shifted(int dx, int dz) => new(X + dx, Z + dz);

    /// <summary>The column <paramref name="steps"/> steps from this one the way <paramref name="side"/> faces.</summary>
    public Column Toward(Side side, int steps = 1)
    {
        var (dx, dz) = side.Outward();
        return Shifted(dx * steps, dz * steps);
    }

    /// <summary>The columns on both sides of a way through this one, square to it and nearest first.</summary>
    /// <param name="move">The way ahead, of which only the direction of each part counts.</param>
    /// <param name="reach">How far off the last column may stand, in blocks.</param>
    public (IReadOnlyList<Column> Right, IReadOnlyList<Column> Left) SquareTo((int Dx, int Dz) move, int reach)
    {
        var from = this;
        return move == (0, 0) ? ([], []) : (Line(Turn.Clockwise), Line(Turn.Anticlockwise));

        IReadOnlyList<Column> Line(Turn turn)
        {
            var (dx, dz) = turn.Direction(Math.Sign(move.Dx), Math.Sign(move.Dz));
            return [.. Enumerable.Range(1, reach).Select(step => from.Shifted(dx * step, dz * step)).TakeWhile(column => from.DistanceTo(column) <= reach)];
        }
    }

    /// <summary>The fewest steps from this column to <paramref name="other"/>, diagonal steps allowed: the larger of
    /// the two axis spans, so a column beside or on a corner is one step away and the column itself none.</summary>
    public int StepsTo(Column other) => Math.Max(Math.Abs(other.X - X), Math.Abs(other.Z - Z));

    /// <summary>The fewest steps from this column to <paramref name="other"/> from side to side, without a diagonal step.</summary>
    public int SideStepsTo(Column other) => Math.Abs(other.X - X) + Math.Abs(other.Z - Z);

    /// <summary>The straight-line distance between the two columns' centres, in blocks.</summary>
    public double DistanceTo(Column other)
    {
        double dx = other.X - X, dz = other.Z - Z;
        return Math.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>The nearest column <paramref name="holds"/> answers true for, searched outward in square rings
    /// from this one (ring 0 is the column itself) up to <paramref name="rings"/>; null where none within holds.
    /// Within a ring the first in z, then x order is taken, so the column named is the same however the caller
    /// stores what it asks about.</summary>
    public Column? NearestWithin(int rings, Func<Column, bool> holds)
    {
        for (var ring = 0; ring <= rings; ring++)
            for (var dz = -ring; dz <= ring; dz++)
                for (var dx = -ring; dx <= ring; dx++)
                {
                    var candidate = new Column(X + dx, Z + dz);
                    if (StepsTo(candidate) != ring) continue;
                    if (holds(candidate)) return candidate;
                }
        return null;
    }

    /// <summary>The offsets a step to a neighbour takes: edges first, then corners.</summary>
    public static IReadOnlyList<(int Dx, int Dz)> Steps(Neighbours neighbours) =>
        neighbours == Neighbours.Eight ? EightSteps : FourSteps;

    private static readonly (int Dx, int Dz)[] FourSteps = [(1, 0), (-1, 0), (0, 1), (0, -1)];
    private static readonly (int Dx, int Dz)[] EightSteps =
        [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];

    /// <summary>Orders columns by x, then by z.</summary>
    public int CompareTo(Column other) => (X, Z).CompareTo((other.X, other.Z));

    /// <summary>The column as a reading prints it.</summary>
    public override string ToString() => $"({X}, {Z})";

    public static implicit operator Column((int X, int Z) column) => new(column.X, column.Z);

    public static implicit operator (int X, int Z)(Column column) => (column.X, column.Z);
}

/// <summary>Which columns count as touching: those that share an edge, or those that share an edge or a
/// corner.</summary>
public enum Neighbours
{
    /// <summary>The four columns that share an edge.</summary>
    Four,

    /// <summary>The eight columns that share an edge or a corner.</summary>
    Eight,
}
