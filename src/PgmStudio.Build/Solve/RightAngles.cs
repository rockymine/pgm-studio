using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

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

    private static readonly Side[] AlongX = [Side.East, Side.West];
    private static readonly Side[] AlongZ = [Side.South, Side.North];

    /// <summary>The columns moved at a corner, each with its new top, the lower cut or higher fill where two meet.</summary>
    public static Dictionary<Column, int> Round(
        IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable)
    {
        bool On(Column cell, int level) => tops.TryGetValue(cell, out var top) && top >= level;

        // How far an edge runs straight from `cell` along `along`: the column stays on its side of the height line
        // and its neighbour across `side` stays on the other.
        int Edge(Column cell, Side along, Side side, int level, bool inside)
        {
            for (var run = 0; ; run++)
            {
                var at = cell.Toward(along, run);
                var across = at.Toward(side);
                if (!tops.ContainsKey(at) || !tops.ContainsKey(across) || On(at, level) != inside || On(across, level) == inside)
                    return run;
            }
        }

        var moves = new Dictionary<Column, int>();
        foreach (var (corner, top) in tops)
            foreach (var level in new[] { top, top + 1 })
            {
                var inside = On(corner, level);
                foreach (var frontX in AlongX)
                    foreach (var frontZ in AlongZ)
                    {
                        var (backX, backZ) = (frontX.Opposite(), frontZ.Opposite());
                        if (!tops.ContainsKey(corner.Toward(frontX)) || !tops.ContainsKey(corner.Toward(frontZ))) continue;
                        if (On(corner.Toward(frontX), level) == inside || On(corner.Toward(frontZ), level) == inside) continue;
                        if (On(corner.Toward(backX), level) != inside || On(corner.Toward(backZ), level) != inside) continue;
                        var alongZ = Edge(corner, backZ, frontX, level, inside);
                        var alongX = Edge(corner, backX, frontZ, level, inside);
                        if (Math.Min(alongX, alongZ) < ShortEdge || Math.Max(alongX, alongZ) < LongEdge) continue;
                        foreach (var cell in new[] { corner, corner.Toward(backX), corner.Toward(backZ) })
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
