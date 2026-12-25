using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>Columns brought to the height of the ground beside them.</summary>
public static class Levelling
{
    /// <summary>How many times single blocks are looked for and levelled.</summary>
    public const int Passes = 2;

    /// <summary>The single blocks brought to the nearest of the three neighbours they stand out from.</summary>
    public static Dictionary<Column, int> OfSingleBlocks(IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable) =>
        MovedTops.Over(tops, Passes, current => MovedTops.Of(current, SingleBlocks.Of(current).Select(block => (block.Cell, block.Nearest)), movable));

    /// <summary>The right angles rounded: a corner that points out of the ground cut a block, one that points in filled.</summary>
    public static Dictionary<Column, int> OfRightAngles(IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable) =>
        MovedTops.Of(tops, RightAngles.InOrder(tops).SelectMany(corner => corner.Cells.Select(cell =>
            (cell, corner.Inside ? Math.Min(tops[cell], corner.Level - 1) : Math.Max(tops[cell], corner.Level)))), movable);
}
