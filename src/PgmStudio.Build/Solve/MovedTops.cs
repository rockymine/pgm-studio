using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>What the moves of a fix come to over a ground: the columns that end at another height, each with its new top.</summary>
internal static class MovedTops
{
    /// <summary>The moves taken together: the higher of two raises, the lower of two cuts, the later of one each.</summary>
    /// <param name="tops">The course each column tops at.</param>
    /// <param name="moves">The columns to move, each with the top it is to have.</param>
    /// <param name="movable">Whether a column may move.</param>
    public static Dictionary<Column, int> Of(IReadOnlyDictionary<Column, int> tops, IEnumerable<(Column Cell, int Top)> moves, Func<Column, bool> movable)
    {
        var moved = new Dictionary<Column, int>();
        foreach (var (cell, top) in moves)
        {
            if (top == tops[cell] || !movable(cell)) continue;
            var before = moved.GetValueOrDefault(cell, top);
            moved[cell] = top > tops[cell] ? Math.Max(before, top) : Math.Min(before, top);
        }
        return moved;
    }

    /// <summary>A change made again over the ground it left, until it moves nothing or <paramref name="passes"/> have run.</summary>
    /// <param name="tops">The course each column tops at.</param>
    /// <param name="passes">The most times it is made.</param>
    /// <param name="change">The columns one pass moves, each with its new top.</param>
    public static Dictionary<Column, int> Over(IReadOnlyDictionary<Column, int> tops, int passes, Func<IReadOnlyDictionary<Column, int>, Dictionary<Column, int>> change)
    {
        var current = new Dictionary<Column, int>(tops);
        for (var pass = 0; pass < passes; pass++)
        {
            var moved = change(current);
            if (moved.Count == 0) break;
            foreach (var (cell, top) in moved) current[cell] = top;
        }
        return current.Where(column => column.Value != tops[column.Key]).ToDictionary(column => column.Key, column => column.Value);
    }
}
