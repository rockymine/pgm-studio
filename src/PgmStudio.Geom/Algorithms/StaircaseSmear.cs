using PgmStudio.Geom;
namespace PgmStudio.Geom.Algorithms;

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
    public const double Scale = 4;

    /// <summary>The noise value at or over which a step slides; the field runs from 0 to 1, so about half the steps
    /// of a wide staircase slide.</summary>
    public const double Threshold = 0.5;

    private static readonly IReadOnlyList<(int X, int Z)> Around = Column.Steps(Neighbours.Four);

    /// <summary>The columns of <paramref name="tops"/> that are raised, each with the top it is given: the foot of a
    /// riser one block high, inside a wide staircase, where the noise field allows. Every column is judged on the tops
    /// as given. Only a column <paramref name="movable"/> allows is raised.</summary>
    /// <param name="tops">The course each column's ground tops at.</param>
    /// <param name="movable">Whether a column may be raised.</param>
    public static Dictionary<(int X, int Z), int> Smear(
        IReadOnlyDictionary<(int X, int Z), int> tops, Func<(int X, int Z), bool> movable)
    {
        var raised = new Dictionary<(int X, int Z), int>();
        foreach (var (cell, top) in tops)
        {
            if (!movable(cell) || Noise(cell.X, cell.Z) < Threshold) continue;
            foreach (var up in Around)
            {
                var uphill = (cell.X + up.X, cell.Z + up.Z);
                if (!tops.TryGetValue(uphill, out var high) || high != top + 1) continue;
                var across = (up.Z, up.X);
                if (1 + Repeat(tops, cell, up, across, 1) + Repeat(tops, cell, up, across, -1) < Rows) continue;
                raised[cell] = top + 1;
                break;
            }
        }
        return raised;
    }

    /// <summary>How many columns beside <paramref name="cell"/>, stepping along <paramref name="across"/> with
    /// <paramref name="sign"/>, stand at its height with the column uphill of each one block higher.</summary>
    private static int Repeat(IReadOnlyDictionary<(int X, int Z), int> tops, (int X, int Z) cell, (int X, int Z) up,
                              (int X, int Z) across, int sign)
    {
        var top = tops[cell];
        for (var count = 0; ; count++)
        {
            var next = (cell.X + across.X * sign * (count + 1), cell.Z + across.Z * sign * (count + 1));
            var uphill = (next.Item1 + up.X, next.Item2 + up.Z);
            if (!tops.TryGetValue(next, out var at) || !tops.TryGetValue(uphill, out var high) || at != top || high != top + 1)
                return count;
        }
    }

    /// <summary>A smooth value from 0 to 1 at a column: hashed values at the corners of <see cref="Scale"/>-sized
    /// cells, eased between.</summary>
    private static double Noise(int x, int z)
    {
        double fx = x / Scale, fz = z / Scale;
        int cellX = (int)Math.Floor(fx), cellZ = (int)Math.Floor(fz);
        double u = fx - cellX, v = fz - cellZ;
        u = u * u * (3 - 2 * u);
        v = v * v * (3 - 2 * v);
        return (Corner(cellX, cellZ) * (1 - u) + Corner(cellX + 1, cellZ) * u) * (1 - v)
             + (Corner(cellX, cellZ + 1) * (1 - u) + Corner(cellX + 1, cellZ + 1) * u) * v;
    }

    private static double Corner(int x, int z)
    {
        var hash = (uint)(x * 374761393 + z * 668265263);
        hash = (hash ^ (hash >> 13)) * 1274126177;
        return ((hash ^ (hash >> 16)) & 0xFFFF) / 65535.0;
    }
}
