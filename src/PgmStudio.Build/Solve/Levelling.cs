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
}
