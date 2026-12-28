using PgmStudio.Geom;

namespace PgmStudio.Analysis.Playability;

/// <summary>The ground a match uses, the ground under something placed, and the dead ground between them.</summary>
public static class GroundCoverage
{
    /// <summary>Dead patches smaller than this are slivers between corridors, not places — counted in the
    /// totals but not named.</summary>
    public const int PatchFloor = 25;

    /// <summary>Cell classes, indexed by the codes in <see cref="Result.Cells"/>.</summary>
    public static readonly string[] Classes = ["void", "reached", "decorated", "dead", "route"];

    /// <summary>Legend colours for the classes, shared by the stage image and any overlay.</summary>
    public static readonly Dictionary<string, string> ClassColors = new()
    {
        ["void"] = "#14161a", ["reached"] = "#2e7d32", ["decorated"] = "#f9a825",
        ["dead"] = "#c62828", ["route"] = "#a5d6a7",
    };

    public const byte Void = 0, Reached = 1, Decorated = 2, Dead = 3, Route = 4;

    /// <summary>One contiguous stretch of dead ground: how big, where its centre sits, and how far its
    /// nearest cell stands from ground the match uses — the numbers that say whether it wants a piece, a
    /// point of interest, or deleting.</summary>
    public sealed record Patch(int Area, int CentroidX, int CentroidZ, int NearestReachedBlocks);

    /// <summary>A waypoint the journeys were walked between, at the cell it was snapped to. <see cref="Kind"/>
    /// is a <c>NavPoint.Kind</c> or <c>crossing</c> for a derived middle seat, so a picture can colour a
    /// spawn apart from a core instead of drawing every origin the same.</summary>
    public sealed record Marker(string Kind, int X, int Z);

    /// <summary>The read: the class of every ground cell (<see cref="Cells"/>, codes above, row-major over
    /// the grid), the shares, and the dead patches worth naming, largest first.
    ///
    /// <para><see cref="Traffic"/> is how many of the <see cref="Journeys"/> cover each cell, row-major on the
    /// same grid — the number the classification throws away. Ground carried by one journey and ground carried
    /// by all of them are both <see cref="Reached"/>, and on a played map the busiest cell sees twenty to a
    /// hundred and sixty times what the quietest does, so membership is the coarse half of the answer and this
    /// is the other one. It is also what says which way round a hole is preferred and which is not.</para></summary>
    public sealed record Result(
        int MinX, int MinZ, int Width, int Height, byte[] Cells,
        int GroundCells, int ReachedCells, int DecoratedCells, int DeadCells,
        double DeadShare, IReadOnlyList<Patch> DeadPatches, int UnnamedDeadPatches, bool HaveRoutes,
        int[] Traffic, int Journeys, IReadOnlyList<Marker> Markers);

    /// <summary>The class of every ground cell, and its dead patches, from the ways already walked.</summary>
    /// <param name="box">The cells the answer covers.</param>
    /// <param name="ground">The cells that are ground.</param>
    /// <param name="used">Whether the match uses a cell.</param>
    /// <param name="traffic">How many ways cover each cell.</param>
    /// <param name="journeys">How many ways were walked.</param>
    /// <param name="route">The cells of the shortest ways.</param>
    /// <param name="markers">The places the ways were walked between.</param>
    /// <param name="dressed">The cells something is placed or painted on, or null for none.</param>
    public static Result Classed(ColumnRect box, IEnumerable<Column> ground, Func<Column, bool> used, IReadOnlyDictionary<Column, int> traffic,
        int journeys, IReadOnlyCollection<Column> route, IReadOnlyList<Marker> markers, Columns? dressed = null)
    {
        var standing = Columns.Of(ground.Where(box.Contains));
        var unused = Columns.Of(standing.Where(cell => !used(cell)));
        var decorated = dressed?.Intersect(unused) ?? Columns.Empty;
        var dead = unused.Except(decorated);

        var cells = new byte[box.Area];
        foreach (var cell in standing) cells[box.IndexOf(cell)] = Reached;
        foreach (var cell in dead) cells[box.IndexOf(cell)] = Dead;
        foreach (var cell in decorated) cells[box.IndexOf(cell)] = Decorated;

        var distances = DistanceToReached(cells, box.Width, box.Depth);
        var (stretches, unnamed) = dead.Stretches(PatchFloor);
        var patches = stretches.Select(stretch => new Patch(stretch.Count, stretch.Middle.X, stretch.Middle.Z,
            stretch.Min(cell => distances[box.IndexOf(cell)]))).ToList();

        foreach (var cell in route.Where(standing.Contains)) cells[box.IndexOf(cell)] = Route;

        var trafficGrid = new int[box.Area];
        foreach (var (cell, count) in traffic.Where(cell => box.Contains(cell.Key))) trafficGrid[box.IndexOf(cell)] = count;

        return new Result(box.MinX, box.MinZ, box.Width, box.Depth, cells,
            standing.Count, standing.Count - unused.Count, decorated.Count, dead.Count,
            standing.Count == 0 ? 0 : (double)dead.Count / standing.Count,
            patches, unnamed, route.Count > 0, trafficGrid, journeys, markers);
    }

    /// <summary>Per-cell cardinal step count over the ground to the nearest reached cell — one multi-source
    /// BFS, so a patch's remoteness is measured round what stands between, not as a line across it.</summary>
    private static int[] DistanceToReached(byte[] cells, int nx, int nz)
    {
        var distances = new int[cells.Length];
        Array.Fill(distances, int.MaxValue);
        var queue = new Queue<int>();
        for (var i = 0; i < cells.Length; i++)
            if (cells[i] == Reached) { distances[i] = 0; queue.Enqueue(i); }

        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            int x = at % nx, z = at / nx;
            foreach (var (neighborX, neighborZ) in (Column[])[(x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1)])
            {
                if (neighborX < 0 || neighborX >= nx || neighborZ < 0 || neighborZ >= nz) continue;
                var next = neighborZ * nx + neighborX;
                if (cells[next] == Void || distances[next] != int.MaxValue) continue;
                distances[next] = distances[at] + 1;
                queue.Enqueue(next);
            }
        }
        // A dead patch the reached ground cannot walk to at all is remote beyond measuring; cap it so a
        // caller sorting by remoteness is not sorting infinities.
        for (var i = 0; i < distances.Length; i++)
            if (distances[i] == int.MaxValue) distances[i] = nx + nz;
        return distances;
    }
}
