using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>Edges of a ground moved a block: downhill where the column at the foot rises onto the one over it.</summary>
public static class EdgeShift
{
    /// <summary>The fewest rows a staircase beside a crease repeats its steps for, for the crease to be jogged.</summary>
    public const int CreaseRows = 3;

    /// <summary>How many times creases are looked for and jogged.</summary>
    public const int CreasePasses = 2;

    /// <summary>Jogs the lower half of every crease beside a wide staircase, which splits it into two offset lines.</summary>
    public static Dictionary<Column, int> OfCreases(IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable) =>
        MovedTops.Over(tops, CreasePasses, current => MovedTops.Of(current,
            StaircaseCreases.Of(current).Where(crease => crease.Width >= CreaseRows)
                .SelectMany(crease => crease.Cells.Skip(crease.Cells.Count / 2).Select(head => Raised(current, head, crease.Side))), movable));

    private static (Column Foot, int Top) Raised(IReadOnlyDictionary<Column, int> tops, Column head, Side down) => (head.Toward(down), tops[head]);
}
