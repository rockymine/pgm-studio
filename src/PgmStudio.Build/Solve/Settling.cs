using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>
/// Ground settled a block at a time: the foot of a tall step rises, and a taller one also loses its top.
/// </summary>
public static class Settling
{
    /// <summary>The tallest step left standing.</summary>
    public const int Talus = 2;

    /// <summary>The fewest blocks a step stands for its top to be cut as well as its foot raised.</summary>
    public const int Cut = 4;

    /// <summary>How far from a tall difference, in columns, the ground settles.</summary>
    public const int Reach = 4;

    /// <summary>The most passes the ground settles over.</summary>
    public const int Passes = 6;

    /// <summary>The ground settled around every tall difference whose head and foot may both move.</summary>
    public static Dictionary<Column, int> OfTallDifferences(IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable)
    {
        var around = new HashSet<Column>();
        foreach (var tall in TallDifferences.Of(tops).Where(tall => movable(tall.Head) && movable(tall.Foot)))
            around.UnionWith(tall.Head.Within(Reach).Cells().Where(cell => tall.Head.SideStepsTo(cell) <= Reach));
        return Settle(tops, around, movable);
    }

    private static Dictionary<Column, int> Settle(IReadOnlyDictionary<Column, int> tops, HashSet<Column> around, Func<Column, bool> movable)
    {
        var current = new Dictionary<Column, int>(tops);
        for (var pass = 0; pass < Passes; pass++)
        {
            var raise = new HashSet<Column>();
            var cut = new HashSet<Column>();
            foreach (var cell in around)
            {
                if (!current.TryGetValue(cell, out var top)) continue;
                foreach (var foot in cell.Beside())
                {
                    if (!around.Contains(foot) || !current.TryGetValue(foot, out var low) || top - low <= Talus) continue;
                    if (movable(foot)) raise.Add(foot);
                    if (top - low >= Cut && movable(cell)) cut.Add(cell);
                }
            }
            if (raise.SetEquals(cut)) break;
            foreach (var cell in raise.Except(cut)) current[cell]++;
            foreach (var cell in cut.Except(raise)) current[cell]--;
        }
        return current.Where(column => column.Value != tops[column.Key]).ToDictionary(column => column.Key, column => column.Value);
    }
}
