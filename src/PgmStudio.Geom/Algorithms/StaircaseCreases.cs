namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// Staircase creases jogged. A crease is where two staircases running down a slope side by side stand one block
/// apart: a straight run of at least <see cref="Shortest"/> columns down a staircase (risers of one, treads up to
/// <see cref="LongestTread"/> long) beside which, on one side, every column stands exactly one block lower. A crease
/// is worst where a staircase beside it is wide, its rows repeating the crease's own steps; where one repeats for at
/// least <see cref="Wide"/> rows, the lower half of the crease is jogged: the first row of the lower staircase rises
/// onto the crease's height there, so the straight line splits into two offset halves.
/// </summary>
public static class StaircaseCreases
{
    /// <summary>The fewest columns a crease runs straight for.</summary>
    public const int Shortest = 4;

    /// <summary>The longest tread of a staircase a crease runs down; a longer one is a flat edge, not a staircase.</summary>
    public const int LongestTread = 2;

    /// <summary>The fewest rows a staircase beside a crease repeats the crease's steps for, for it to be jogged.</summary>
    public const int Wide = 3;

    /// <summary>How many times the board is jogged: a half still as long as <see cref="Shortest"/> is jogged again.</summary>
    public const int Passes = 2;

    /// <summary>A share of a crease's columns a row of a staircase beside it matches, for the row to count as
    /// repeating the crease's steps.</summary>
    private const double Repeats = 0.8;

    /// <summary>One crease: its columns in order down the slope, the side its lower staircase lies on, and the most
    /// rows either staircase beside it repeats its steps for.</summary>
    public sealed record Crease(IReadOnlyList<(int X, int Z)> Cells, (int X, int Z) Side, int Width);

    /// <summary>Every crease of <paramref name="tops"/>. A column off the surface ends a crease and is no row.</summary>
    /// <param name="tops">The course each column's ground tops at.</param>
    public static List<Crease> Find(IReadOnlyDictionary<(int X, int Z), int> tops)
    {
        var found = new List<Crease>();
        foreach (var axis in Column.Steps(Neighbours.Four).Where(step => step.Dx + step.Dz > 0))
            foreach (var side in Column.Steps(Neighbours.Four).Where(step => step.Dx * axis.Dx + step.Dz * axis.Dz == 0))
            {
                bool Offset((int X, int Z) cell) =>
                    tops.TryGetValue(cell, out var top) && tops.TryGetValue((cell.X + side.Item1, cell.Z + side.Item2), out var beside)
                    && top - beside == 1;
                foreach (var start in tops.Keys)
                {
                    if (!Offset(start) || Offset((start.X - axis.Item1, start.Z - axis.Item2))) continue;
                    var cells = new List<(int X, int Z)> { start };
                    while (Offset((cells[^1].X + axis.Item1, cells[^1].Z + axis.Item2)))
                        cells.Add((cells[^1].X + axis.Item1, cells[^1].Z + axis.Item2));
                    if (cells.Count < Shortest || !Staircase(tops, cells)) continue;
                    var high = 1 + Rows(tops, cells, (-side.Item1, -side.Item2), drop: 0);
                    var low = Rows(tops, cells, side, drop: 1);
                    var downhill = tops[cells[^1]] < tops[cells[0]] ? cells : Enumerable.Reverse(cells).ToList();
                    found.Add(new Crease(downhill, side, Math.Max(high, low)));
                }
            }
        return found;
    }

    /// <summary>The columns of <paramref name="tops"/> that are raised, each with the top it is given: along the lower
    /// half of every crease at least <see cref="Wide"/> rows wide on one side, the column beside it on the lower
    /// staircase rises onto the crease's height. Every pass reads the tops the pass before it left. Only a column
    /// <paramref name="movable"/> allows is raised.</summary>
    /// <param name="tops">The course each column's ground tops at.</param>
    /// <param name="movable">Whether a column may be raised.</param>
    public static Dictionary<(int X, int Z), int> Jog(
        IReadOnlyDictionary<(int X, int Z), int> tops, Func<(int X, int Z), bool> movable)
    {
        var current = new Dictionary<(int X, int Z), int>(tops);
        var raised = new Dictionary<(int X, int Z), int>();
        for (var pass = 0; pass < Passes; pass++)
        {
            var moves = new Dictionary<(int X, int Z), int>();
            foreach (var crease in Find(current).Where(crease => crease.Width >= Wide))
                for (var at = crease.Cells.Count / 2; at < crease.Cells.Count; at++)
                {
                    var cell = crease.Cells[at];
                    var below = (cell.X + crease.Side.X, cell.Z + crease.Side.Z);
                    if (movable(below)) moves[below] = Math.Max(moves.GetValueOrDefault(below, int.MinValue), current[cell]);
                }
            if (moves.Count == 0) break;
            foreach (var (cell, top) in moves)
            {
                current[cell] = top;
                if (top == tops[cell]) raised.Remove(cell);
                else raised[cell] = top;
            }
        }
        return raised;
    }

    /// <summary>Whether a run of columns climbs or falls one way, with risers of one and treads no longer than
    /// <see cref="LongestTread"/>, rising at least <see cref="Shortest"/> − 2 times.</summary>
    private static bool Staircase(IReadOnlyDictionary<(int X, int Z), int> tops, List<(int X, int Z)> cells)
    {
        var steps = cells.Zip(cells.Skip(1), (from, to) => tops[to] - tops[from]).ToList();
        if (steps.Any(step => Math.Abs(step) > 1) || steps.Where(step => step != 0).Distinct().Count() > 1) return false;
        if (steps.Count(step => step != 0) < Shortest - 2) return false;
        int tread = 1, longest = 1;
        foreach (var step in steps)
        {
            tread = step == 0 ? tread + 1 : 1;
            longest = Math.Max(longest, tread);
        }
        return longest <= LongestTread;
    }

    /// <summary>How many rows beyond the crease, stepping along <paramref name="direction"/>, repeat its columns'
    /// heights less <paramref name="drop"/>.</summary>
    private static int Rows(IReadOnlyDictionary<(int X, int Z), int> tops, List<(int X, int Z)> cells, (int X, int Z) direction, int drop)
    {
        for (var row = 1; ; row++)
        {
            var same = cells.Count(cell => tops.TryGetValue((cell.X + direction.X * row, cell.Z + direction.Z * row), out var top)
                                           && top == tops[cell] - drop);
            if (same < Repeats * cells.Count) return row - 1;
        }
    }
}
