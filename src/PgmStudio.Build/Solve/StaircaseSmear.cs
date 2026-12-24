using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>
/// Wide staircases smeared. A staircase whose rows repeat the same steps for at least <see cref="Rows"/> rows side by
/// side reads as a block of stairs; its steps slide one block downhill in blobs a few blocks across, wherever a smooth
/// noise field of cell size <see cref="Scale"/> stands at or over <see cref="Threshold"/>, so the rows stop repeating
/// each other. A step slides where the column at the foot of its riser rises onto it. The field depends on the
/// column alone, so the same ground smears the same way every build.
/// </summary>
public static class StaircaseSmear
{
    /// <summary>The fewest rows side by side a staircase repeats its steps for, for it to be smeared.</summary>
    public const int Rows = 6;

    /// <summary>The noise field's cell size, in blocks: about the width of a blob.</summary>
    public const int Scale = 4;

    /// <summary>The noise value at or over which a step slides; the field runs from 0 to 1, so about half the steps
    /// of a wide staircase slide.</summary>
    public const double Threshold = 0.5;

    private static readonly Side[] Around = [Side.East, Side.West, Side.South, Side.North];

    /// <summary>The columns raised at the foot of a one block riser inside a wide staircase, each with its new top.</summary>
    public static Dictionary<Column, int> Smear(
        IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable)
    {
        var raised = new Dictionary<Column, int>();
        foreach (var (cell, top) in tops)
        {
            if (!movable(cell) || Noise(cell.X, cell.Z) < Threshold) continue;
            foreach (var up in Around)
            {
                if (!tops.TryGetValue(cell.Toward(up), out var high) || high != top + 1) continue;
                if (1 + Repeat(tops, cell, up, up.Turned(Turn.Clockwise)) + Repeat(tops, cell, up, up.Turned(Turn.Anticlockwise)) < Rows) continue;
                raised[cell] = top + 1;
                break;
            }
        }
        return raised;
    }

    private static int Repeat(IReadOnlyDictionary<Column, int> tops, Column cell, Side up, Side across)
    {
        var top = tops[cell];
        for (var count = 0; ; count++)
        {
            var next = cell.Toward(across, count + 1);
            if (!tops.TryGetValue(next, out var at) || !tops.TryGetValue(next.Toward(up), out var high) || at != top || high != top + 1)
                return count;
        }
    }

    /// <summary>A smooth value from 0 to 1 at a column: hashed values at the corners of <see cref="Scale"/>-sized
    /// cells, eased between.</summary>
    private static double Noise(int x, int z)
    {
        var cell = Column.CellHolding(x, z, Scale);
        var (east, south) = cell.FirstBlock(Scale).OffsetTo((x, z));
        double Corner(int dx, int dz)
        {
            var corner = cell.Shifted(dx, dz);
            return (ValueNoise.Bits(corner.X, corner.Z, 0) & 0xFFFF) / 65535.0;
        }
        double across = Eased((double)east / Scale), down = Eased((double)south / Scale);
        return (Corner(0, 0) * (1 - across) + Corner(1, 0) * across) * (1 - down)
             + (Corner(0, 1) * (1 - across) + Corner(1, 1) * across) * down;
    }

    private static double Eased(double share) => share * share * (3 - 2 * share);
}
