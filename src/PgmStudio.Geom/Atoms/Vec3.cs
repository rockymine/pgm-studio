namespace PgmStudio.Geom;

/// <summary>
/// A point or direction in continuous world space. The dressing algorithms grow shapes in three dimensions
/// before anything is rounded to a block — a limb centerline, a leaf-cluster centre, a blob's offset from its
/// own middle — and rounding those to integers as they are built is what makes a smooth curve read as a
/// staircase. So the geometry stays continuous here and meets the grid once, at the point a volume is filled.
/// </summary>
public readonly record struct Vec3(double X, double Y, double Z)
{
    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator *(Vec3 v, double k) => new(v.X * k, v.Y * k, v.Z * k);

    /// <summary>Each part multiplied by the same part of <paramref name="shares"/>.</summary>
    public Vec3 Scaled(Vec3 shares) => new(X * shares.X, Y * shares.Y, Z * shares.Z);

    /// <summary>Turned about the vertical by a share of a full turn, x toward z.</summary>
    public Vec3 Turned(double share)
    {
        var turn = share * 2 * Math.PI;
        var (cosTurn, sinTurn) = (Math.Cos(turn), Math.Sin(turn));
        return new(X * cosTurn - Z * sinTurn, Y, Z * cosTurn + X * sinTurn);
    }

    /// <summary>Turned about the vertical by a turn of the grid, its height kept.</summary>
    public Vec3 Turned(Turn turn)
    {
        var (x, z) = turn.Linear(X, Z);
        return new(x, Y, z);
    }

    /// <summary>Turned about an axis through the origin, right-handed, by degrees.</summary>
    /// <param name="axis">The axis: <c>x</c>, <c>y</c> or <c>z</c>.</param>
    /// <param name="degrees">The angle of the turn.</param>
    /// <param name="stretched">Whether the other two axes grow to keep the reach.</param>
    public Vec3 Rotated(char axis, double degrees, bool stretched = false)
    {
        var angle = degrees * Math.PI / 180;
        var (cos, sin) = (Math.Cos(angle), Math.Sin(angle));
        var turned = axis switch
        {
            'x' => new Vec3(X, Y * cos - Z * sin, Y * sin + Z * cos),
            'y' => new Vec3(X * cos + Z * sin, Y, Z * cos - X * sin),
            _ => new Vec3(X * cos - Y * sin, X * sin + Y * cos, Z),
        };
        if (!stretched) return turned;
        var grown = 1 / Math.Abs(cos);
        return turned.Scaled(new Vec3(axis == 'x' ? 1 : grown, axis == 'y' ? 1 : grown, axis == 'z' ? 1 : grown));
    }

    /// <summary>How far this reaches along a direction of unit length.</summary>
    public double Dot(Vec3 along) => X * along.X + Y * along.Y + Z * along.Z;

    /// <summary>The direction square to this and <paramref name="other"/>: x and y give z.</summary>
    public Vec3 Cross(Vec3 other) => new(Y * other.Z - Z * other.Y, Z * other.X - X * other.Z, X * other.Y - Y * other.X);

    /// <summary>Where a move by it along the ground carries a point.</summary>
    public (double X, double Z) Moves(double x, double z) => (x + X, z + Z);

    /// <summary>Whether another point lies less than <paramref name="reach"/> away along x and along z, at any height.</summary>
    public bool Beside(Vec3 other, double reach) => Math.Abs(X - other.X) < reach && Math.Abs(Z - other.Z) < reach;

    public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

    /// <summary>The same direction at unit length; a zero vector answers straight up, so a caller that has lost
    /// its heading grows upward rather than collapsing to a point.</summary>
    private bool PrintMembers(System.Text.StringBuilder builder)
    {
        builder.Append($"X = {X}, Y = {Y}, Z = {Z}");
        return true;
    }

    /// <summary>Every block a straight line from here to <paramref name="to"/> passes through, in order, the block holding this point left out.</summary>
    public IEnumerable<BlockPlace> BlocksTo(Vec3 to)
    {
        var delta = to - this;
        var (x, y, z) = Column.BlockHolding(X, Y, Z);
        var (endX, endY, endZ) = Column.BlockHolding(to.X, to.Y, to.Z);
        var (stepX, nextX, crossX) = Crossings(X, delta.X);
        var (stepY, nextY, crossY) = Crossings(Y, delta.Y);
        var (stepZ, nextZ, crossZ) = Crossings(Z, delta.Z);
        var steps = Math.Abs(endX - x) + Math.Abs(endY - y) + Math.Abs(endZ - z);
        for (var taken = 0; taken < steps; taken++)
        {
            if (nextX <= nextY && nextX <= nextZ) { x += stepX; nextX += crossX; }
            else if (nextY <= nextZ) { y += stepY; nextY += crossY; }
            else { z += stepZ; nextZ += crossZ; }
            yield return new BlockPlace(x, y, z);
        }
    }

    private static (int Step, double Next, double Cross) Crossings(double start, double delta)
    {
        if (delta == 0) return (0, double.PositiveInfinity, double.PositiveInfinity);
        var boundary = delta > 0 ? Math.Floor(start) + 1 : Math.Floor(start);
        return (delta > 0 ? 1 : -1, (boundary - start) / delta, Math.Abs(1 / delta));
    }

    public Vec3 Normalized => Length is var len && len > 1e-9 ? this * (1 / len) : new Vec3(0, 1, 0);
}
