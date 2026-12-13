using PgmStudio.Geom;
namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// Long step edges broken. Where a step's edge runs straight along an axis for at least <see cref="LongestRun"/>
/// blocks, pieces of it from <see cref="ShortestPiece"/> to <see cref="LongestPiece"/> blocks long move a block
/// downhill, with gaps of 2 to 4 blocks between them: over a riser one block high the ground below rises onto the step,
/// and over a taller riser the step is cut back a block, since rising there only makes a taller face. Where the pieces
/// fall is hashed from the edge and the pass, so neighbouring steps are staggered and a later pass breaks an edge at
/// other places than an earlier one.
/// </summary>
public static class StepEdges
{
    /// <summary>The fewest blocks a step's edge runs straight for, for it to be broken.</summary>
    public const int LongestRun = 8;

    /// <summary>The shortest piece of an edge that moves.</summary>
    public const int ShortestPiece = 3;

    /// <summary>The longest piece of an edge that moves.</summary>
    public const int LongestPiece = 5;

    private static readonly IReadOnlyList<(int X, int Z)> Downhill = Column.Steps(Neighbours.Four);

    /// <summary>The columns of <paramref name="tops"/> that are moved, each with the top it is given. Every edge is
    /// found on the tops as given; a column two pieces move takes the higher rise, or the lower cut. Only a column
    /// <paramref name="movable"/> allows is moved.</summary>
    /// <param name="tops">The course each column's ground tops at.</param>
    /// <param name="movable">Whether a column may be moved.</param>
    /// <param name="pass">Which time this fix runs over the ground, from 0: it places the pieces.</param>
    public static Dictionary<(int X, int Z), int> Break(
        IReadOnlyDictionary<(int X, int Z), int> tops, Func<(int X, int Z), bool> movable, int pass)
    {
        var seed = 2 * pass;
        int Hash(int x, int z, int salt)
        {
            var hash = (uint)(x * 374761393 + z * 668265263 + (salt + seed * 1013) * 2246822519u);
            hash = (hash ^ (hash >> 13)) * 1274126177;
            return (int)((hash ^ (hash >> 16)) & 0x7FFF);
        }

        var moves = new Dictionary<(int X, int Z), int>();
        foreach (var down in Downhill)
        {
            var along = (down.Z, down.X);
            int Riser((int X, int Z) cell) =>
                tops.TryGetValue(cell, out var top) && tops.TryGetValue((cell.X + down.X, cell.Z + down.Z), out var below) ? top - below : 0;
            foreach (var start in tops.Keys)
            {
                var before = (start.X - along.Item1, start.Z - along.Item2);
                if (Riser(start) < 1 || (Riser(before) >= 1 && tops[before] == tops[start])) continue;
                var run = new List<(int X, int Z)> { start };
                while (true)
                {
                    var next = (run[^1].X + along.Item1, run[^1].Z + along.Item2);
                    if (Riser(next) < 1 || tops[next] != tops[start]) break;
                    run.Add(next);
                }
                if (run.Count < LongestRun) continue;
                var at = 1 + Hash(start.X, start.Z, 1) % 3;
                while (at + ShortestPiece <= run.Count - 1)
                {
                    var length = Math.Min(ShortestPiece + Hash(start.X, start.Z, at) % (LongestPiece - ShortestPiece + 1), run.Count - 1 - at);
                    for (var piece = at; piece < at + length; piece++)
                    {
                        var cell = run[piece];
                        if (Riser(cell) == 1)
                        {
                            var below = (cell.X + down.X, cell.Z + down.Z);
                            if (movable(below)) moves[below] = Math.Max(moves.GetValueOrDefault(below, int.MinValue), tops[cell]);
                        }
                        else if (movable(cell)) moves[cell] = Math.Min(moves.GetValueOrDefault(cell, int.MaxValue), tops[cell] - 1);
                    }
                    at += length + 2 + Hash(start.X, start.Z, at + 7) % 3;
                }
            }
        }
        return moves;
    }
}
