using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>One crease: a straight line down a slope beside which every column on one side stands a block lower.</summary>
/// <param name="Cells">Its columns, down the slope.</param>
/// <param name="Side">The side its lower staircase lies on.</param>
/// <param name="Width">The most rows a staircase beside it repeats its steps for.</param>
public sealed record Crease(IReadOnlyList<Column> Cells, Side Side, int Width);

/// <summary>The creases of a ground: where two staircases running down a slope side by side stand one block apart.</summary>
public static class StaircaseCreases
{
    /// <summary>The fewest columns a crease runs straight for.</summary>
    public const int Shortest = 4;

    /// <summary>The longest tread of a staircase a crease runs down; a longer one is a flat edge, not a staircase.</summary>
    public const int LongestTread = 2;

    /// <summary>A share of a crease's columns a row of a staircase beside it matches, for the row to count as
    /// repeating the crease's steps.</summary>
    private const double Repeats = 0.8;

    private static readonly (Side Along, Side[] Across)[] Runs =
        [(Side.East, [Side.South, Side.North]), (Side.South, [Side.East, Side.West])];

    /// <summary>Every crease, ending where the surface ends.</summary>
    /// <param name="tops">The course each column tops at.</param>
    /// <param name="shortest">The fewest columns a crease runs straight for.</param>
    /// <param name="longestTread">The longest tread of a staircase a crease runs down.</param>
    public static List<Crease> Of(IReadOnlyDictionary<Column, int> tops, int shortest = Shortest, int longestTread = LongestTread)
    {
        var found = new List<Crease>();
        foreach (var (along, across) in Runs)
            foreach (var side in across)
            {
                bool Offset(Column cell) =>
                    tops.TryGetValue(cell, out var top) && tops.TryGetValue(cell.Toward(side), out var beside)
                    && top - beside == 1;
                foreach (var start in tops.Keys)
                {
                    if (!Offset(start) || Offset(start.Toward(along.Opposite()))) continue;
                    var cells = new List<Column> { start };
                    while (cells[^1].Toward(along) is var next && Offset(next)) cells.Add(next);
                    if (cells.Count < shortest || !Staircase(tops, cells, shortest - 2, longestTread)) continue;
                    var high = 1 + Rows(tops, cells, side.Opposite(), drop: 0);
                    var low = Rows(tops, cells, side, drop: 1);
                    var downhill = tops[cells[^1]] < tops[cells[0]] ? cells : Enumerable.Reverse(cells).ToList();
                    found.Add(new Crease(downhill, side, Math.Max(high, low)));
                }
            }
        return found;
    }

    private static bool Staircase(IReadOnlyDictionary<Column, int> tops, List<Column> cells, int fewestRisers, int longestTread)
    {
        var steps = cells.Zip(cells.Skip(1), (from, to) => tops[to] - tops[from]).ToList();
        if (steps.Any(step => Math.Abs(step) > 1) || steps.Where(step => step != 0).Distinct().Count() > 1) return false;
        if (steps.Count(step => step != 0) < fewestRisers) return false;
        int tread = 1, longest = 1;
        foreach (var step in steps)
        {
            tread = step == 0 ? tread + 1 : 1;
            longest = Math.Max(longest, tread);
        }
        return longest <= longestTread;
    }

    private static int Rows(IReadOnlyDictionary<Column, int> tops, List<Column> cells, Side side, int drop)
    {
        for (var row = 1; ; row++)
        {
            var same = cells.Count(cell => tops.TryGetValue(cell.Toward(side, row), out var top)
                                           && top == tops[cell] - drop);
            if (same < Repeats * cells.Count) return row - 1;
        }
    }
}
