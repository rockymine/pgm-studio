namespace PgmStudio.Geom;

/// <summary>One block column of the world: every block at <see cref="X"/>, <see cref="Z"/> whatever its height.
/// It is the unit a footprint, a hole, a zone and a walk are counted in, and the unit square <c>[X, X+1) ×
/// [Z, Z+1)</c> a PGM region tests at its centre <c>(X + ½, Z + ½)</c>.</summary>
/// <param name="X">The column's block on the x axis.</param>
/// <param name="Z">The column's block on the z axis.</param>
public readonly record struct Column(int X, int Z)
{
    /// <summary>The four columns that share an edge with this one.</summary>
    public IEnumerable<Column> Beside(Neighbours neighbours = Neighbours.Four)
    {
        foreach (var (dx, dz) in Steps(neighbours)) yield return new Column(X + dx, Z + dz);
    }

    /// <summary>The column holding a point, the block PGM reads a location as standing in.</summary>
    public static Column Holding(double x, double z) => new(AxisHolding(x), AxisHolding(z));

    /// <summary>The block holding a point of world space: the column holding it, at the course holding its height.</summary>
    public static (int X, int Y, int Z) BlockHolding(double x, double y, double z) =>
        (AxisHolding(x), AxisHolding(y), AxisHolding(z));

    /// <summary>The block on one axis whose span from its corner to one past it holds <paramref name="at"/>.</summary>
    public static int AxisHolding(double at) => (int)Math.Floor(at);

    /// <summary>The point at the middle of the column, where a test of the column is taken.</summary>
    public double[] Centre => [X + 0.5, Z + 0.5];

    /// <summary>This column moved by <paramref name="dx"/> and <paramref name="dz"/>.</summary>
    public Column Shifted(int dx, int dz) => new(X + dx, Z + dz);

    /// <summary>The fewest steps from this column to <paramref name="other"/>, diagonal steps allowed: the larger of
    /// the two axis spans, so a column beside or on a corner is one step away and the column itself none.</summary>
    public int StepsTo(Column other) => Math.Max(Math.Abs(other.X - X), Math.Abs(other.Z - Z));

    /// <summary>The straight-line distance between the two columns' centres, in blocks.</summary>
    public double DistanceTo(Column other)
    {
        double dx = other.X - X, dz = other.Z - Z;
        return Math.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>The columns at most <paramref name="steps"/> steps away, itself among them, in z then x order.</summary>
    public IEnumerable<Column> Within(int steps)
    {
        for (var dz = -steps; dz <= steps; dz++)
            for (var dx = -steps; dx <= steps; dx++) yield return new Column(X + dx, Z + dz);
    }

    /// <summary>The columns exactly <paramref name="steps"/> steps away, in z then x order.</summary>
    public IEnumerable<Column> Ring(int steps)
    {
        var centre = this;
        return Within(steps).Where(column => centre.StepsTo(column) == steps);
    }

    /// <summary>The nearest column <paramref name="holds"/> answers true for, searched outward in square rings
    /// from this one (ring 0 is the column itself) up to <paramref name="rings"/>; null where none within holds.
    /// Within a ring the first in z, then x order is taken, so the column named is the same however the caller
    /// stores what it asks about.</summary>
    public Column? NearestWithin(int rings, Func<Column, bool> holds)
    {
        for (var ring = 0; ring <= rings; ring++)
            foreach (var candidate in Ring(ring))
                if (holds(candidate)) return candidate;
        return null;
    }

    /// <summary>The straight-nearest column within <paramref name="steps"/> that <paramref name="holds"/>, ties to the first in z then x.</summary>
    public Column? Closest(int steps, Func<Column, bool> holds)
    {
        var centre = this;
        Column? closest = null;
        var least = double.PositiveInfinity;
        foreach (var candidate in Within(steps))
            if (centre.DistanceTo(candidate) < least && holds(candidate)) (closest, least) = (candidate, centre.DistanceTo(candidate));
        return closest;
    }

    /// <summary>The offsets a step to a neighbour takes: edges first, then corners.</summary>
    public static IReadOnlyList<(int Dx, int Dz)> Steps(Neighbours neighbours) =>
        neighbours == Neighbours.Eight ? EightSteps : FourSteps;

    private static readonly (int Dx, int Dz)[] FourSteps = [(1, 0), (-1, 0), (0, 1), (0, -1)];
    private static readonly (int Dx, int Dz)[] EightSteps =
        [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];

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
