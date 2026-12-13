using PgmStudio.Geom;
namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// Single blocks evened: a column standing a block or more above three of its neighbours is cut to the highest of
/// the three lower ones, and one a block or more below three of them is filled to the lowest of the three higher
/// ones. It removes the holes, lone blocks, spur tips and indents a ground's stages leave, the knobs along a
/// board's outline, and the two ends of a ridge or trench one block wide, and leaves every wider shape as it
/// stands.
/// </summary>
public static class SingleBlocks
{
    /// <summary>How many of its neighbours a column stands out from to be evened, and how many it needs to be
    /// judged at all: a column on the board's outline has three, and a corner, with two, is never judged.</summary>
    public const int StandsOutFrom = 3;

    /// <summary>How many times the board is evened: a column evened can leave a neighbour standing out, and the
    /// second pass takes it.</summary>
    public const int Passes = 2;

    private static readonly IReadOnlyList<(int X, int Z)> Around = Column.Steps(Neighbours.Four);

    /// <summary>The columns of <paramref name="tops"/> that are evened, each with the top it is given. Every pass
    /// reads the tops the pass before it left and moves its columns together, so the answer does not depend on
    /// the order the columns are read in. A column is judged against the neighbours <paramref name="tops"/> holds,
    /// so an outline column is judged against its three, and only where <paramref name="movable"/> allows; a
    /// neighbour that may not move still counts as one.</summary>
    /// <param name="tops">The course each column's ground tops at.</param>
    /// <param name="movable">Whether a column may be evened.</param>
    public static Dictionary<(int X, int Z), int> Even(
        IReadOnlyDictionary<(int X, int Z), int> tops, Func<(int X, int Z), bool> movable)
    {
        var current = new Dictionary<(int X, int Z), int>(tops);
        var evened = new Dictionary<(int X, int Z), int>();
        var neighbours = new List<int>(4);
        for (var pass = 0; pass < Passes; pass++)
        {
            var moves = new List<((int X, int Z) Cell, int Top)>();
            foreach (var (cell, here) in current)
            {
                if (!movable(cell)) continue;
                neighbours.Clear();
                foreach (var (dx, dz) in Around)
                    if (current.TryGetValue((cell.X + dx, cell.Z + dz), out var next)) neighbours.Add(next);
                if (neighbours.Count < StandsOutFrom) continue;
                int higher = neighbours.Count(next => next > here), lower = neighbours.Count(next => next < here);
                if (higher < StandsOutFrom && lower < StandsOutFrom) continue;
                neighbours.Sort();
                moves.Add((cell, higher >= StandsOutFrom
                    ? neighbours[neighbours.Count - StandsOutFrom]
                    : neighbours[StandsOutFrom - 1]));
            }
            if (moves.Count == 0) break;
            foreach (var (cell, top) in moves)
            {
                current[cell] = top;
                if (top == tops[cell]) evened.Remove(cell);
                else evened[cell] = top;
            }
        }
        return evened;
    }
}
