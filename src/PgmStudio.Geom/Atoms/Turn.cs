namespace PgmStudio.Geom;

/// <summary>One of the eight ways a square lands on itself, with <c>x</c> rightward and <c>z</c> downward.</summary>
public enum Turn
{
    /// <summary>The shape as it is.</summary>
    None,
    /// <summary>Left and right swapped: <c>(x, z) → (W − x, z)</c>.</summary>
    FlipX,
    /// <summary>Top and bottom swapped: <c>(x, z) → (x, H − z)</c>.</summary>
    FlipZ,
    /// <summary>Mirrored across the top-left diagonal: <c>(x, z) → (z, x)</c>.</summary>
    Transpose,
    /// <summary>A quarter turn taking the top edge to the right: <c>(x, z) → (H − z, x)</c>.</summary>
    Clockwise,
    /// <summary>A quarter turn taking the top edge to the left: <c>(x, z) → (z, W − x)</c>.</summary>
    Anticlockwise,
    /// <summary>A half turn: <c>(x, z) → (W − x, H − z)</c>.</summary>
    HalfTurn,
    /// <summary>Mirrored across the top-right diagonal: <c>(x, z) → (H − z, W − x)</c>.</summary>
    AntiTranspose,
}

/// <summary>What a <see cref="Turn"/> does to a direction, a point about a centre, a box and a rectangle in it.</summary>
public static class Turns
{
    /// <summary>Whether the turn swaps the two axes.</summary>
    public static bool Transposes(this Turn turn) =>
        turn is Turn.Transpose or Turn.Clockwise or Turn.Anticlockwise or Turn.AntiTranspose;

    /// <summary>Whether the turn swaps left and right hands.</summary>
    public static bool Reflects(this Turn turn) =>
        turn is Turn.FlipX or Turn.FlipZ or Turn.Transpose or Turn.AntiTranspose;

    /// <summary>The turn that undoes this one.</summary>
    public static Turn Inverse(this Turn turn) => turn switch
    {
        Turn.Clockwise => Turn.Anticlockwise,
        Turn.Anticlockwise => Turn.Clockwise,
        _ => turn,
    };

    /// <summary>The single turn that equals making this turn first and <paramref name="next"/> second.</summary>
    public static Turn Then(this Turn turn, Turn next)
    {
        var (eastX, eastZ) = turn.Direction(1, 0);
        var (southX, southZ) = turn.Direction(0, 1);
        var (east, south) = (next.Direction(eastX, eastZ), next.Direction(southX, southZ));
        return Array.Find(All, one => one.Direction(1, 0) == east && one.Direction(0, 1) == south);
    }

    private static readonly Turn[] All = Enum.GetValues<Turn>();

    /// <summary>The turn of <paramref name="quarters"/> quarter turns clockwise.</summary>
    public static Turn Quarters(int quarters) => (((quarters % 4) + 4) % 4) switch
    {
        1 => Turn.Clockwise,
        2 => Turn.HalfTurn,
        3 => Turn.Anticlockwise,
        _ => Turn.None,
    };

    /// <summary>The box's extent after the turn.</summary>
    public static (int Width, int Height) Extent(this Turn turn, int width, int height) =>
        turn.Transposes() ? (height, width) : (width, height);

    /// <summary>A direction after the turn.</summary>
    public static (int Dx, int Dz) Direction(this Turn turn, int dx, int dz)
    {
        var (x, z) = turn.Linear(dx, dz);
        return ((int)x, (int)z);
    }

    /// <summary>An offset after the turn, which no box or centre enters.</summary>
    public static (double Dx, double Dz) Linear(this Turn turn, double dx, double dz) => turn switch
    {
        Turn.FlipX => (-dx, dz),
        Turn.FlipZ => (dx, -dz),
        Turn.Transpose => (dz, dx),
        Turn.Clockwise => (-dz, dx),
        Turn.Anticlockwise => (dz, -dx),
        Turn.HalfTurn => (-dx, -dz),
        Turn.AntiTranspose => (-dz, -dx),
        _ => (dx, dz),
    };

    /// <summary>A point after the turn about the centre (<paramref name="cx"/>, <paramref name="cz"/>).</summary>
    public static (double X, double Z) About(this Turn turn, double x, double z, double cx, double cz)
    {
        if (turn == Turn.None) return (x, z);
        var (dx, dz) = turn.Linear(x - cx, z - cz);
        return (cx + dx, cz + dz);
    }

    /// <summary>The cell a cell lands on after the turn about the centre, its middle turned.</summary>
    public static (int X, int Z) CellAbout(this Turn turn, int x, int z, double cx, double cz)
    {
        var (px, pz) = turn.About(x + 0.5, z + 0.5, cx, cz);
        return ((int)Math.Floor(px), (int)Math.Floor(pz));
    }

    /// <summary>A size after the turn, its width and depth swapped by a quarter turn.</summary>
    public static BlockSize Size(this Turn turn, BlockSize size) => turn.Transposes() ? size with { Width = size.Depth, Depth = size.Width } : size;

    /// <summary>A rectangle after the turn about the centre, unrounded.</summary>
    public static Rectangle RectAbout(this Turn turn, Rectangle rect, double cx, double cz) => Rectangle.Around(
    [
        turn.About(rect.MinX, rect.MinZ, cx, cz), turn.About(rect.MinX, rect.MaxZ, cx, cz),
        turn.About(rect.MaxX, rect.MinZ, cx, cz), turn.About(rect.MaxX, rect.MaxZ, cx, cz),
    ]);

    /// <summary>The normal of the plane a mirror turns across, or null for a turn that is no mirror.</summary>
    public static (double X, double Z)? Normal(this Turn turn) => turn switch
    {
        Turn.FlipX => (1, 0),
        Turn.FlipZ => (0, 1),
        Turn.Transpose => (1, -1),
        Turn.AntiTranspose => (1, 1),
        _ => null,
    };

    /// <summary>A box-local position after the turn, in the turned box.</summary>
    public static (double X, double Z) Point(this Turn turn, double x, double z, int width, int height)
    {
        var (dx, dz) = turn.Linear(x, z);
        var (farX, farZ) = turn.Linear(width, height);
        return (dx - Math.Min(farX, 0), dz - Math.Min(farZ, 0));
    }

    /// <summary>A rectangle of cells after the turn: its two corners turned and re-bounded.</summary>
    public static ColumnRect Rect(this Turn turn, ColumnRect rect, int width, int height)
    {
        var (x1, z1) = turn.Point(rect.MinX, rect.MinZ, width, height);
        var (x2, z2) = turn.Point(rect.MaxX, rect.MaxZ, width, height);
        int minX = (int)Math.Min(x1, x2), minZ = (int)Math.Min(z1, z2);
        return ColumnRect.FromSize(minX, minZ, (int)Math.Max(x1, x2) - minX, (int)Math.Max(z1, z2) - minZ);
    }
}
