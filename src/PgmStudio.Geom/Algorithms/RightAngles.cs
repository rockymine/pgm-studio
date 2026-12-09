namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// Right angles rounded: where two straight edges of a height line meet square, the corner is cut a block if it
/// points out of the ground at or above that height and filled a block if it points into it. A corner counts where
/// its shorter edge runs straight for at least <see cref="ShortEdge"/> blocks and its longer for at least
/// <see cref="LongEdge"/>; the corner column and the first column along each edge are the ones moved.
/// </summary>
public static class RightAngles
{
    /// <summary>The fewest blocks the shorter edge of a corner runs straight for it to be rounded.</summary>
    public const int ShortEdge = 3;

    /// <summary>The fewest blocks the longer edge of a corner runs straight for it to be rounded.</summary>
    public const int LongEdge = 4;

    private static readonly int[] Signs = [1, -1];

    /// <summary>The columns of <paramref name="tops"/> that are moved, each with the top it is given. Every corner
    /// is found on the tops as given, so the answer does not depend on the order the columns are read in; a column
    /// two corners move takes the lower cut or the higher fill. Only a column <paramref name="movable"/> allows is
    /// moved, and a column off the surface is no edge.</summary>
    /// <param name="tops">The course each column's ground tops at.</param>
    /// <param name="movable">Whether a column may be moved.</param>
    public static Dictionary<(int X, int Z), int> Round(
        IReadOnlyDictionary<(int X, int Z), int> tops, Func<(int X, int Z), bool> movable)
    {
        bool On((int X, int Z) cell, int level) => tops.TryGetValue(cell, out var top) && top >= level;

        // How far an edge runs straight from `cell` along `along`: the column stays on its side of the height line
        // and its neighbour across `side` stays on the other.
        int Edge((int X, int Z) cell, (int X, int Z) along, (int X, int Z) side, int level, bool inside)
        {
            for (var run = 0; ; run++)
            {
                var at = (cell.X + along.X * run, cell.Z + along.Z * run);
                var across = (at.Item1 + side.X, at.Item2 + side.Z);
                if (!tops.ContainsKey(at) || !tops.ContainsKey(across) || On(at, level) != inside || On(across, level) == inside)
                    return run;
            }
        }

        var moves = new Dictionary<(int X, int Z), int>();
        foreach (var ((x, z), top) in tops)
            foreach (var level in new[] { top, top + 1 })
            {
                var inside = On((x, z), level);
                foreach (var ax in Signs)
                    foreach (var az in Signs)
                    {
                        // the corner's two neighbours across +ax and +az lie on the other side of the height line,
                        // the two across -ax and -az on its own side
                        if (!tops.ContainsKey((x + ax, z)) || !tops.ContainsKey((x, z + az))) continue;
                        if (On((x + ax, z), level) == inside || On((x, z + az), level) == inside) continue;
                        if (On((x - ax, z), level) != inside || On((x, z - az), level) != inside) continue;
                        var alongZ = Edge((x, z), (0, -az), (ax, 0), level, inside);
                        var alongX = Edge((x, z), (-ax, 0), (0, az), level, inside);
                        if (Math.Min(alongX, alongZ) < ShortEdge || Math.Max(alongX, alongZ) < LongEdge) continue;
                        foreach (var cell in new[] { (x, z), (x - ax, z), (x, z - az) })
                        {
                            if (!tops.TryGetValue(cell, out var at) || !movable(cell)) continue;
                            var want = inside ? (at >= level ? level - 1 : at) : (at < level ? level : at);
                            if (want == at) continue;
                            moves[cell] = moves.TryGetValue(cell, out var prior)
                                ? (inside ? Math.Min(prior, want) : Math.Max(prior, want))
                                : want;
                        }
                    }
            }
        return moves;
    }
}
