namespace PgmStudio.Geom.Algorithms;

/// <summary>
/// Boundary tracing over a set of integer grid cells. <see cref="TracePerimeter"/> walks the outer edge of one
/// connected landmass clockwise (Moore-neighbour tracing, Jacob's stopping criterion) and numbers each outer
/// boundary cell 0..n-1 around the loop — the arc index a caller reads to wrap something continuously around a
/// footprint, corners included. Interior cells are on no outer boundary and simply do not appear in the result.
/// <see cref="TurnAt"/> then measures how sharply the loop bends at a cell, which is what tells a corner from a
/// curve on a shape that only exists as squares.
/// </summary>
public static class GridBoundary
{
    /// <summary>The span, in perimeter cells either side, that a bend is measured over. It is the scale at which
    /// "corner" is a question at all: under about four the raster's own staircase reads as turning, and above it
    /// no arc tighter than roughly that radius can still count as curved. Five sits between the two, holding a
    /// straight shallow edge at a few degrees while leaving a right angle at ninety. Every caller measuring a
    /// ring reads the same one, so a wall and the plateau beside it answer at the same scale.</summary>
    public const int CornerWindow = 5;

    // Clockwise 8-neighbour offsets starting due north (z−1), so a "turn right" is +1 around the ring.
    private static readonly (int dx, int dz)[] Cw =
        [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

    /// <summary>The outer boundary cells of a landmass with their place on the clockwise trace, counted from the top left cell.</summary>
    public static Dictionary<Column, int> TracePerimeter(IEnumerable<Column> landmass)
    {
        var cells = landmass as HashSet<Column> ?? new HashSet<Column>(landmass);
        var arc = new Dictionary<Column, int>();
        if (cells.Count == 0) return arc;

        bool Solid(int x, int z) => cells.Contains((x, z));
        static int Idx(int dx, int dz) { for (var i = 0; i < 8; i++) if (Cw[i].dx == dx && Cw[i].dz == dz) return i; return -1; }

        var start = cells.OrderBy(c => c.Z).ThenBy(c => c.X).First();   // on the boundary, entered from the west
        var p = start;
        int backIdx = Idx(-1, 0), s = 0;
        // The walk repeats once it stands on the same cell coming from the same direction, at most 8 steps per cell.
        var walked = new HashSet<(Column Cell, int Back)>();
        if (!arc.ContainsKey(start)) arc[start] = s++;
        while (walked.Add((p, backIdx)))
        {
            int found = -1;
            for (var k = 1; k <= 8; k++)
            {
                int idx = (backIdx + k) % 8;
                if (Solid(p.X + Cw[idx].dx, p.Z + Cw[idx].dz)) { found = idx; break; }
            }
            if (found < 0) break;                                       // isolated cell
            var c = p.Shifted(Cw[found].dx, Cw[found].dz);
            int prevIdx = (found - 1 + 8) % 8;                          // last background checked = new backtrack
            int newBack = Idx(p.X + Cw[prevIdx].dx - c.X, p.Z + Cw[prevIdx].dz - c.Z);
            if (!arc.ContainsKey(c)) arc[c] = s++;
            p = c; backIdx = newBack;
        }
        return arc;
    }

    /// <summary>How far the loop turns at <paramref name="index"/> in degrees, between the chords <paramref name="window"/> cells to either side.</summary>
    public static double TurnAt(IReadOnlyList<Column> loop, int index, int window)
    {
        var count = loop.Count;
        if (count < 3) return 0;

        // A window wider than half the loop would read the same cell on both sides and measure nothing.
        var reach = Math.Max(1, Math.Min(window, (count - 1) / 2));
        var here = loop[((index % count) + count) % count];
        var behind = loop[((index - reach) % count + count) % count];
        var ahead = loop[((index + reach) % count + count) % count];

        double inX = here.X - behind.X, inZ = here.Z - behind.Z;
        double outX = ahead.X - here.X, outZ = ahead.Z - here.Z;
        if ((inX == 0 && inZ == 0) || (outX == 0 && outZ == 0)) return 0;

        var cross = inX * outZ - inZ * outX;
        var dot = inX * outX + inZ * outZ;
        return Math.Abs(Math.Atan2(cross, dot)) * 180.0 / Math.PI;
    }

    /// <summary>The loop of a <see cref="TracePerimeter"/> result in walking order, from arc 0.</summary>
    public static Column[] Loop(IReadOnlyDictionary<Column, int> perimeter)
    {
        var loop = new Column[perimeter.Count];
        foreach (var (cell, arc) in perimeter) loop[arc] = cell;
        return loop;
    }

    /// <summary>The <see cref="TurnAt"/> of every boundary cell.</summary>
    public static Dictionary<Column, double> Turns(IReadOnlyDictionary<Column, int> perimeter,
                                                           int window)
    {
        var loop = Loop(perimeter);
        var turns = new Dictionary<Column, double>(loop.Length);
        for (var index = 0; index < loop.Length; index++) turns[loop[index]] = TurnAt(loop, index, window);
        return turns;
    }

    /// <summary>The axis the loop runs along at this cell, <see cref="RunAlongX"/> or <see cref="RunAlongZ"/>.</summary>
    public static int RunAt(IReadOnlyList<Column> loop, int index, int window)
    {
        var count = loop.Count;
        if (count < 2) return RunAlongX;

        var reach = Math.Max(1, Math.Min(window, (count - 1) / 2));
        var behind = loop[((index - reach) % count + count) % count];
        var ahead = loop[((index + reach) % count + count) % count];
        return Math.Abs(ahead.X - behind.X) >= Math.Abs(ahead.Z - behind.Z) ? RunAlongX : RunAlongZ;
    }

    /// <summary>The loop runs east–west here, so a block with a direction lies along x.</summary>
    public const int RunAlongX = 1;

    /// <summary>The loop runs north–south here, so a block with a direction lies along z.</summary>
    public const int RunAlongZ = 2;

    /// <summary>The loop turns here, so the cell has an exposed face on <em>both</em> axes — a corner. No
    /// horizontal direction can face outward on two faces at right angles, so a block with a direction of its
    /// own has to stand upright at one. <see cref="RunAt"/> never answers this: on a traced outline a corner is
    /// a staircase of short runs rather than a cell, and only a caller that knows its shape exactly (a
    /// rectangular footprint) can name one.</summary>
    public const int RunsBothWays = 3;

    /// <summary>Every boundary cell mapped to its <see cref="RunAt"/>, the companion to <see cref="Turns"/>.</summary>
    public static Dictionary<Column, int> Runs(IReadOnlyDictionary<Column, int> perimeter,
                                                       int window)
    {
        var loop = Loop(perimeter);
        var runs = new Dictionary<Column, int>(loop.Length);
        for (var index = 0; index < loop.Length; index++) runs[loop[index]] = RunAt(loop, index, window);
        return runs;
    }
}
