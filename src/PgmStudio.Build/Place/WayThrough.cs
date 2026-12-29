using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>The ways between the waypoints of the bare board, each walked again without the ground a building takes.</summary>
public sealed class WayThrough
{
    /// <summary>How far a waypoint may be moved to find ground to stand on, in blocks. A goal floats over its
    /// own terrain and a spawn sits in a room, so the cell a marker names is not always a cell to walk from.
    /// </summary>
    private const int SnapRadius = 8;

    private sealed class Route(WalkPlace from, WalkPlace to, int bare, HashSet<Column> cells)
    {
        public WalkPlace From { get; } = from;
        public WalkPlace To { get; } = to;
        public int Bare { get; } = bare;
        public HashSet<Column> Cells { get; set; } = cells;
    }

    private readonly WalkGround board;
    private readonly List<Route> routes;
    private readonly HashSet<Column> standing = [];

    private WayThrough(WalkGround board, List<Route> routes)
    {
        this.board = board;
        this.routes = routes;
    }

    /// <summary>Whether any pair of waypoints has a route to protect. A board with one waypoint, or one whose
    /// waypoints do not connect in the first place, has nothing this can measure.</summary>
    public bool HasRoutes => routes.Count > 0;

    /// <summary>Reads the bare board: the walk over its surface and the shortest route between every pair of waypoints.</summary>
    /// <param name="surfaceTop">The terrain's height at each cell.</param>
    /// <param name="waypoints">The cells the map is played between: spawns, monuments, goals.</param>
    public static WayThrough Of(IReadOnlyDictionary<Column, int> surfaceTop,
                                IReadOnlyList<Column> waypoints)
    {
        var board = WalkGround.OfSpans(
            surfaceTop.Where(column => column.Value > 0)
                      .Select(column => (column.Key.X, column.Key.Z, 0, column.Value - 1)), []);

        var seats = new List<WalkPlace>();
        foreach (var waypoint in waypoints)
        {
            if (waypoint.NearestWithin(SnapRadius, near => board.Footprint.Contains(near)) is not { } cell) continue;
            if (board.Stand(cell) is { } seat && !seats.Contains(seat)) seats.Add(seat);
        }

        var routes = new List<Route>();
        for (var i = 0; i < seats.Count; i++)
            for (var j = i + 1; j < seats.Count; j++)
            {
                if (Walk.Between(seats[i], seats[j], board) is not { } path) continue;
                routes.Add(new Route(seats[i], seats[j], path.Cost.Distance, [.. path.Cells]));
            }
        return new WayThrough(board, routes);
    }

    /// <summary>Puts a piece on the board and answers null, or a finding where it closes or lengthens a way.</summary>
    /// <param name="pieceId">What the finding names.</param>
    /// <param name="footprint">Every cell the piece occupies, across the whole orbit.</param>
    /// <param name="rules">What the map states of the rules, or null.</param>
    public Finding? Admit(string pieceId, IReadOnlyCollection<Column> footprint, IReadOnlyList<StatedRule>? rules = null)
    {
        var rule = PastCriteria.WayStaysOpen;
        var line = rules?.LastOrDefault(stated => stated.Name == rule.Name
            && (stated.For is null || stated.For.Contains(pieceId) || stated.For.Contains(PieceKinds.House)));
        var most = line is { Most: { } stated } ? (int)Math.Floor(stated) : PastCriteria.LongerMost;
        var open = line is { Lifts: true } || line?.Verdict is Verdicts.Complaint or Verdicts.Report;
        var covered = new HashSet<Column>(footprint);

        var crossed = routes.Where(route => route.Cells.Overlaps(covered)).ToList();
        if (crossed.Count == 0 || open)
        {
            standing.UnionWith(covered);
            return null;
        }

        var left = WaysPast.Without(board, Columns.Of(standing.Concat(covered)));
        var walked = new List<(Route Route, WalkPath Path)>(crossed.Count);
        foreach (var route in crossed)
        {
            var way = $"between ({route.From.X}, {route.From.Z}) and ({route.To.X}, {route.To.Z})";
            if (Walk.Between(route.From, route.To, left) is not { } again)
                return Closes(pieceId, $"closes the only way {way}");
            if (again.Cost.Distance - route.Bare is var longer && longer > most)
                return Closes(pieceId, $"makes the way {way} {longer} blocks longer, more than {most} blocks");
            walked.Add((route, again));
        }

        standing.UnionWith(covered);
        foreach (var (route, path) in walked) route.Cells = [.. path.Cells];
        return null;
    }

    private static Finding Closes(string pieceId, string how) =>
        new(PastCriteria.WayStaysOpen.Alias!, $"building '{pieceId}' {how}", PastCriteria.WayStaysOpen.Verdict, Subjects: [pieceId]);
}
