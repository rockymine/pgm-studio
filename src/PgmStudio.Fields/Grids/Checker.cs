namespace PgmStudio.Fields.Grids;

/// <summary>Squares of two kinds alternating over a plane.</summary>
public static class Checker
{
    /// <summary>Which of the two squares a cell falls on, 0 or 1.</summary>
    /// <param name="side">Square side in blocks, at least 1.</param>
    public static int Parity(int along, int across, int side)
    {
        var width = Math.Max(1, side);
        return (Square(along, width) + Square(across, width)) & 1;
    }

    private static int Square(int value, int side) =>
        value >= 0 ? value / side : -((-value + side - 1) / side);
}
