using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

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

    private const int SaltStride = -99338871;

    private static readonly Side[] Downhill = [Side.East, Side.West, Side.South, Side.North];

    /// <summary>The columns moved along a straight edge, each with its new top, <paramref name="pass"/> placing the pieces.</summary>
    public static Dictionary<Column, int> Break(
        IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable, int pass)
    {
        int Hash(Column start, int salt) =>
            (int)(ValueNoise.Bits(start.X, start.Z, unchecked((salt + 2 * pass * 1013) * SaltStride)) & 0x7FFF);

        var moves = new Dictionary<Column, int>();
        foreach (var down in Downhill)
        {
            var along = down.Turned(Turn.Transpose);
            int Riser(Column cell) =>
                tops.TryGetValue(cell, out var top) && tops.TryGetValue(cell.Toward(down), out var below) ? top - below : 0;
            foreach (var start in tops.Keys)
            {
                var before = start.Toward(along.Opposite());
                if (Riser(start) < 1 || (Riser(before) >= 1 && tops[before] == tops[start])) continue;
                var run = new List<Column> { start };
                while (true)
                {
                    var next = run[^1].Toward(along);
                    if (Riser(next) < 1 || tops[next] != tops[start]) break;
                    run.Add(next);
                }
                if (run.Count < LongestRun) continue;
                var at = 1 + Hash(start, 1) % 3;
                while (at + ShortestPiece <= run.Count - 1)
                {
                    var length = Math.Min(ShortestPiece + Hash(start, at) % (LongestPiece - ShortestPiece + 1), run.Count - 1 - at);
                    for (var piece = at; piece < at + length; piece++)
                    {
                        var cell = run[piece];
                        if (Riser(cell) == 1)
                        {
                            var below = cell.Toward(down);
                            if (movable(below)) moves[below] = Math.Max(moves.GetValueOrDefault(below, int.MinValue), tops[cell]);
                        }
                        else if (movable(cell)) moves[cell] = Math.Min(moves.GetValueOrDefault(cell, int.MaxValue), tops[cell] - 1);
                    }
                    at += length + 2 + Hash(start, at + 7) % 3;
                }
            }
        }
        return moves;
    }
}
