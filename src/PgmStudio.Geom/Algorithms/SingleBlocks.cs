using PgmStudio.Geom;
namespace PgmStudio.Geom.Algorithms;

/// <summary>Evens single blocks of a surface: a column over or under three of its neighbours takes the nearest height of the three.</summary>
public static class SingleBlocks
{
    /// <summary>How many neighbours a column stands out from to be evened, and the fewest it needs.</summary>
    public const int StandsOutFrom = 3;

    /// <summary>How many times the surface is evened.</summary>
    public const int Passes = 2;

    private static readonly IReadOnlyList<(int X, int Z)> Around = Column.Steps(Neighbours.Four);

    /// <summary>The columns evened against the neighbours the surface holds, each with its new top.</summary>
    public static Dictionary<Column, int> Even(
        IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable)
    {
        var current = new Dictionary<Column, int>(tops);
        var evened = new Dictionary<Column, int>();
        var neighbours = new List<int>(4);
        for (var pass = 0; pass < Passes; pass++)
        {
            var moves = new List<(Column Cell, int Top)>();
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
