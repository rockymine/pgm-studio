using PgmStudio.Geom;
namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// Steep walls graded. A wall is a step of at least <see cref="Wall"/> blocks between two neighbouring columns. Around
/// each, within <see cref="Reach"/> columns, every step taller than <see cref="Talus"/> settles a block at a time: its
/// foot rises a block, and where it is still <see cref="Cut"/> blocks or more its top is also cut a block, pass after
/// pass, until none there is taller than the talus or <see cref="Passes"/> have run. More is filled than cut, so a
/// wall becomes a run of steps of one and two leaning out over its foot.
/// </summary>
public static class SteepWalls
{
    /// <summary>The fewest blocks a step stands for it to be a wall: a face a hill breaks into, not a slope's
    /// steeper stretch.</summary>
    public const int Wall = 6;

    /// <summary>The fewest blocks a step near a wall stands for its top to be cut as well as its foot raised.</summary>
    public const int Cut = 4;

    /// <summary>The tallest step left standing near a wall.</summary>
    public const int Talus = 2;

    /// <summary>How far from a wall, in columns, the ground settles.</summary>
    public const int Reach = 4;

    /// <summary>The most passes the ground settles over.</summary>
    public const int Passes = 6;

    private static readonly IReadOnlyList<(int X, int Z)> Around = Column.Steps(Neighbours.Four);

    /// <summary>The columns of <paramref name="tops"/> that are moved, each with the top it is given. The walls are
    /// found on the tops as given; every pass reads the tops the pass before left and moves each column a block at
    /// most, so the answer does not depend on the order the columns are read in. Only a column
    /// <paramref name="movable"/> allows is moved, and a wall needs both of its columns movable, so a wall a held shape
    /// stands for is left.</summary>
    /// <param name="tops">The course each column's ground tops at.</param>
    /// <param name="movable">Whether a column may be moved.</param>
    public static Dictionary<(int X, int Z), int> Grade(
        IReadOnlyDictionary<(int X, int Z), int> tops, Func<(int X, int Z), bool> movable)
    {
        var near = new HashSet<(int X, int Z)>();
        foreach (var (cell, top) in tops)
            foreach (var (dx, dz) in Around)
            {
                var next = (cell.X + dx, cell.Z + dz);
                if (!tops.TryGetValue(next, out var other) || top - other < Wall || !movable(cell) || !movable(next)) continue;
                for (var x = -Reach; x <= Reach; x++)
                    for (var z = -Reach; z <= Reach; z++)
                        if (Math.Abs(x) + Math.Abs(z) <= Reach) near.Add((cell.X + x, cell.Z + z));
            }

        var current = new Dictionary<(int X, int Z), int>(tops);
        for (var pass = 0; pass < Passes; pass++)
        {
            var raise = new HashSet<(int X, int Z)>();
            var cut = new HashSet<(int X, int Z)>();
            foreach (var cell in near)
            {
                if (!current.TryGetValue(cell, out var top)) continue;
                foreach (var (dx, dz) in Around)
                {
                    var foot = (cell.X + dx, cell.Z + dz);
                    if (!near.Contains(foot) || !current.TryGetValue(foot, out var low)) continue;
                    var step = top - low;
                    if (step <= Talus) continue;
                    if (movable(foot)) raise.Add(foot);
                    if (step >= Cut && movable(cell)) cut.Add(cell);
                }
            }
            var moved = false;
            foreach (var cell in raise.Except(cut)) { current[cell]++; moved = true; }
            foreach (var cell in cut.Except(raise)) { current[cell]--; moved = true; }
            if (!moved) break;
        }
        return current.Where(entry => entry.Value != tops[entry.Key]).ToDictionary(entry => entry.Key, entry => entry.Value);
    }
}
