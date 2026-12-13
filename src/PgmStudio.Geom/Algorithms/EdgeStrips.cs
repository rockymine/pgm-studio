using PgmStudio.Geom;
namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// The staircase along the board's edge broken up. Where the outermost column and the one inside it stand level and
/// climb along the edge together, each riser runs straight across both: a face two blocks wide, the edge's version of
/// the even stairs. At every such riser the upper step gives way: on a step of <see cref="LongStep"/> rows or more both
/// columns drop a block over half of it, at most <see cref="MostRows"/>, and the inner column of the row after, which
/// moves the riser along the edge; on a shorter step the inner column of its first row drops, which sets the riser
/// back a row behind the outline. A riser of one block before a step of one row is a slope and stays. The edge is a
/// column whose neighbour on one side is off the surface.
/// </summary>
public static class EdgeStrips
{
    /// <summary>The most rows of a step both columns drop over.</summary>
    public const int MostRows = 5;

    /// <summary>The fewest rows a step runs for along the edge for its riser to be moved along: both columns drop over
    /// half of it.</summary>
    public const int LongStep = 4;

    private static readonly IReadOnlyList<(int X, int Z)> Outward = Column.Steps(Neighbours.Four);

    /// <summary>The columns of <paramref name="tops"/> that are lowered, each with the top it is given. Every riser is
    /// found on the tops as given, and a column drops only where it may move.</summary>
    /// <param name="tops">The course each column's ground tops at.</param>
    /// <param name="movable">Whether a column may be moved.</param>
    public static Dictionary<(int X, int Z), int> Trim(
        IReadOnlyDictionary<(int X, int Z), int> tops, Func<(int X, int Z), bool> movable)
    {
        var moves = new Dictionary<(int X, int Z), int>();
        void Lower((int X, int Z) cell)
        {
            if (movable(cell) && tops.TryGetValue(cell, out var top))
                moves[cell] = Math.Min(moves.GetValueOrDefault(cell, int.MaxValue), top - 1);
        }
        foreach (var outward in Outward)
        {
            (int X, int Z) In((int X, int Z) cell) => (cell.X - outward.X, cell.Z - outward.Z);
            bool Edge((int X, int Z) cell) => tops.ContainsKey(cell) && !tops.ContainsKey((cell.X + outward.X, cell.Z + outward.Z));
            // the height of a level pair at the edge, or null where the edge and its inner column differ
            int? Pair((int X, int Z) cell) =>
                Edge(cell) && tops.TryGetValue(In(cell), out var inner) && tops[cell] == inner ? inner : null;
            foreach (var step in new[] { (outward.Z, outward.X), (-outward.Z, -outward.X) })
                foreach (var below in tops.Keys)
                {
                    if (Pair(below) is not { } low) continue;
                    (int X, int Z) above = (below.X + step.Item1, below.Z + step.Item2);
                    if (Pair(above) is not { } high || high <= low) continue;
                    var rows = 1;
                    while (Pair((above.X + step.Item1 * rows, above.Z + step.Item2 * rows)) == high) rows++;
                    if (rows == 1 && high - low == 1) continue;
                    var both = rows >= LongStep ? Math.Min(MostRows, rows / 2) : 0;
                    for (var row = 0; row < both; row++)
                    {
                        (int X, int Z) cell = (above.X + step.Item1 * row, above.Z + step.Item2 * row);
                        Lower(cell);
                        Lower(In(cell));
                    }
                    if (both < rows) Lower(In((above.X + step.Item1 * both, above.Z + step.Item2 * both)));
                }
        }
        return moves;
    }

}
