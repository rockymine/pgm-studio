using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>Columns brought to the height of the ground beside them.</summary>
public static class Levelling
{
    /// <summary>How many times single blocks are looked for and levelled.</summary>
    public const int Passes = 2;

    /// <summary>The single blocks brought to the nearest of the three neighbours they stand out from.</summary>
    public static Dictionary<Column, int> OfSingleBlocks(IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable)
    {
        var current = new Dictionary<Column, int>(tops);
        var levelled = new Dictionary<Column, int>();
        for (var pass = 0; pass < Passes; pass++)
        {
            var found = SingleBlocks.Of(current).Where(block => movable(block.Cell)).ToList();
            if (found.Count == 0) break;
            foreach (var block in found)
            {
                current[block.Cell] = block.Nearest;
                if (block.Nearest == tops[block.Cell]) levelled.Remove(block.Cell);
                else levelled[block.Cell] = block.Nearest;
            }
        }
        return levelled;
    }

    /// <summary>The right angles rounded: a corner that points out of the ground cut a block, one that points in filled.</summary>
    public static Dictionary<Column, int> OfRightAngles(IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable)
    {
        var levelled = new Dictionary<Column, int>();
        foreach (var corner in RightAngles.InOrder(tops))
            foreach (var cell in corner.Cells.Where(movable))
            {
                var top = tops[cell];
                var wanted = corner.Inside ? Math.Min(top, corner.Level - 1) : Math.Max(top, corner.Level);
                if (wanted == top) continue;
                var before = levelled.GetValueOrDefault(cell, wanted);
                levelled[cell] = corner.Inside ? Math.Min(before, wanted) : Math.Max(before, wanted);
            }
        return levelled;
    }
}
