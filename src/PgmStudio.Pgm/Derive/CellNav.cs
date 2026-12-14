using PgmStudio.Geom;
using PgmStudio.Pgm.Boards;
using PgmStudio.Pgm.Render;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Derive;

/// <summary>One place a journey starts or ends, on the fanned board, in cells. <see cref="K"/> is the orbit
/// image it belongs to, so a two-team board answers each team's own copy under the same <see cref="Id"/>.</summary>
public sealed record CellPoi(string Id, string Kind, int K, int X, int Z)
{
    public (int X, int Z) Cell => (X, Z);
}

/// <summary>
/// A sketch's board as a coarse navigable cell set, one tier below the built world: every standing cell as
/// ground, named for the owner and image it is, and every build cell beyond them as bridge, a void a player
/// crosses by placing blocks. Every cell stands at one height, so a walk over it counts cells and climbs
/// nothing.
/// </summary>
public sealed class CellNav
{
    public IReadOnlySet<(int X, int Z)> Ground { get; }
    public IReadOnlySet<(int X, int Z)> Bridge { get; }
    public IReadOnlySet<(int X, int Z)> Navigable { get; }

    /// <summary>Which piece image owns each ground cell — the name a route is read back in, so a walk can be
    /// said aloud as a piece sequence rather than as a list of coordinates.</summary>
    public IReadOnlyDictionary<(int X, int Z), string> PieceAt { get; }

    /// <summary>The authored role behind each name in <see cref="PieceAt"/> — spawn, wool room, piece — so a
    /// reader can group by what a piece <em>is</em> before reading which one it is.</summary>
    public IReadOnlyDictionary<string, string> RoleOf { get; }

    /// <summary>The enclosed voids of <see cref="Navigable"/>, largest first — the holes a route may have a
    /// way round. Every one is a pocket the outside flood cannot reach, so an open bay is not one.</summary>
    public IReadOnlyList<HashSet<(int X, int Z)>> Holes { get; }

    /// <summary>Every marker the intent states, at every image.</summary>
    public IReadOnlyList<CellPoi> Pois { get; }

    /// <summary>The board's extent in cells — every navigable cell and every hole falls inside it.</summary>
    public CellRect Bounds { get; }

    /// <summary>Blocks per cell, so a cell answer can be quoted in the unit an author states a rule in.</summary>
    public int Cell { get; }

    private CellNav(HashSet<(int X, int Z)> ground, HashSet<(int X, int Z)> bridge,
        Dictionary<(int X, int Z), string> pieceAt, Dictionary<string, string> roleOf,
        List<HashSet<(int X, int Z)>> holes, List<CellPoi> pois, CellRect bounds, int cell)
    {
        Ground = ground;
        Bridge = bridge;
        RoleOf = roleOf;
        var navigable = new HashSet<(int X, int Z)>(ground);
        navigable.UnionWith(bridge);
        Navigable = navigable;
        PieceAt = pieceAt;
        Holes = holes;
        Pois = pois;
        Bounds = bounds;
        Cell = cell;
    }

    /// <summary>The ground a <see cref="Walk"/> runs over at cell fidelity: standing cells to stand on and build
    /// cells to bridge, all at one height.</summary>
    public WalkGround Walkable() => new(Seat(Ground), Seat(Bridge), Bounds, Cell);

    /// <summary>
    /// The ground a team is <b>barred from</b>, read off the board's own rooms: the two <c>enter</c> patterns
    /// the studio writes into every map it compiles (<c>docs/pgm/filter-patterns.md</c> §1.1, §1.2). A team
    /// may not walk into another team's <b>spawn</b>, and may not walk into the <b>wool room it defends</b> —
    /// the second being the defining rule of the mode, since a team that could stand in its own room would
    /// never have to leave it.
    ///
    /// <para>A room belongs to the orbit image it is fanned to: image <c>k</c>'s wool is the one image
    /// <c>k</c> defends and everyone else steals, so image <c>k</c>'s room bars image <c>k</c> and admits the
    /// rest.</para>
    /// </summary>
    public IReadOnlySet<(int X, int Z)> Barred(int team) =>
        Ground.Where(cell => PieceAt.TryGetValue(cell, out var piece)
            && RoleOf.GetValueOrDefault(BaseId(piece), "") is var role
            && (role == "spawn" ? ImageOf(piece) != team : role == "wool-room" && ImageOf(piece) == team))
        .ToHashSet();

    /// <summary>One team's own ground: the same walk with everything <see cref="Barred"/> takes out. The twin
    /// of <c>Analysis.WorldWalk.For</c> at the tier below it, so a cell-tier read and a world-tier one narrow
    /// by the same rules and a journey costs what the team walking it can actually walk.
    ///
    /// <para>A marker is still snapped on the shared ground and looked up here. Snapping on this one would
    /// slide a barred objective sideways until it found a cell the team may stand on and report the walk to
    /// that cell as the walk to the objective, which is a different number wearing the right name.</para>
    /// </summary>
    public WalkGround For(int team) =>
        Barred(team) is { Count: > 0 } barred
            ? Walkable().Narrowed(Navigable.Where(cell => !barred.Contains(cell)).ToHashSet())
            : Walkable();

    /// <summary>The orbit image a fanned piece name belongs to — <c>piece-7#1</c> is image 1, a bare
    /// <c>piece-7</c> image 0.</summary>
    public static int ImageOf(string piece) =>
        piece.IndexOf('#') is var hash && hash < 0 ? 0 : int.Parse(piece[(hash + 1)..]);

    /// <summary>The cells as walk places, every one at height 0.</summary>
    private static HashSet<WalkPlace> Seat(IEnumerable<(int X, int Z)> cells)
        => [.. cells.Select(cell => new WalkPlace(cell.X, cell.Z, 0))];

    /// <summary>A board's ground as cells: its standing cells as ground, owned by the owner each
    /// carries and named for the image it is, its build cells beyond them as bridge, every owner a spawn or a wool
    /// room stands on in that role, and <paramref name="pois"/> as the places a journey runs between. A ground
    /// read off a sketch states no surface a walk climbs between, so every cell stands at one height.</summary>
    public static CellNav Of(BoardGround board, IEnumerable<CellPoi> pois)
    {
        var ground = board.Filled.Keys.ToHashSet();
        var bridge = board.Build.Where(cell => !ground.Contains(cell)).ToHashSet();
        var pieceAt = board.Filled.ToDictionary(entry => entry.Key,
            entry => entry.Value.K == 0 ? entry.Value.Owner : $"{entry.Value.Owner}#{entry.Value.K}");
        var roleOf = board.Filled.Values.Select(value => value.Owner).Distinct().ToDictionary(owner => owner,
            owner => board.SpawnOwners.Contains(owner) ? PieceRoles.Spawn
                : board.WoolOwners.Contains(owner) ? PieceRoles.WoolRoom : PieceRoles.Piece);
        var navigable = new HashSet<(int X, int Z)>(ground);
        navigable.UnionWith(bridge);
        var bounds = navigable.Count == 0 ? new CellRect(0, 0, 0, 0) : Cells.BoundingBox([.. navigable]);
        var holes = Pockets(navigable, bounds);
        holes.Sort((a, b) => b.Count.CompareTo(a.Count));
        return new CellNav(ground, bridge, pieceAt, roleOf, holes, [.. pois], bounds, board.Cell);
    }

    /// <summary>Snap a cell onto the navigable set: a place an author names need not stand on ground, and a walk from a cell that is not walkable
    /// answers nothing rather than answering about the nearest place that is.</summary>
    public (int X, int Z)? Snap((int X, int Z) cell, int radius = 4) =>
        Cells.SnapToWalkable(cell, Navigable, radius);

    /// <summary>A fanned owner name back to the id the sketch states (<c>piece-7#1</c> → <c>piece-7</c>) — what
    /// a cell of <see cref="PieceAt"/> is called in the document, as opposed to which orbit image it is.</summary>
    public static string BaseId(string name)
    {
        var hash = name.IndexOf('#');
        return hash < 0 ? name : name[..hash];
    }

    /// <summary>The named POIs, one entry per distinct marker id and orbit image, in a stable order — the
    /// demand set a coverage read walks over, before any arbitrary origin is added to it.</summary>
    public IEnumerable<CellPoi> Waypoints() =>
        Pois.Where(p => p.Kind is "spawn" or "wool" or "destroyable" or "core")
            .OrderBy(p => p.Kind, StringComparer.Ordinal).ThenBy(p => p.K).ThenBy(p => p.Id, StringComparer.Ordinal);

    // The enclosed void components of a cell set: flood the outside from a one-cell margin, and every empty
    // cell the flood never reached is trapped. Same rule the closure measurement states, read here over the
    // navigable mask rather than over the solid one, because a build zone is a crossing and closes a hole.
    private static List<HashSet<(int X, int Z)>> Pockets(IReadOnlySet<(int X, int Z)> filled, CellRect bounds)
    {
        var pockets = new List<HashSet<(int X, int Z)>>();
        if (filled.Count == 0) return pockets;

        int minX = bounds.X - 1, minZ = bounds.Z - 1, maxX = bounds.MaxX, maxZ = bounds.MaxZ;
        bool Inside(int x, int z) => x >= minX && x <= maxX && z >= minZ && z <= maxZ;

        var outside = new HashSet<(int X, int Z)> { (minX, minZ) };
        var queue = new Queue<(int X, int Z)>();
        queue.Enqueue((minX, minZ));
        while (queue.Count > 0)
        {
            var cell = queue.Dequeue();
            foreach (var neighbour in Cells.N4(cell))
                if (Inside(neighbour.Item1, neighbour.Item2) && !filled.Contains(neighbour) && outside.Add(neighbour))
                    queue.Enqueue(neighbour);
        }

        var seen = new HashSet<(int X, int Z)>();
        for (var x = minX; x <= maxX; x++)
            for (var z = minZ; z <= maxZ; z++)
            {
                var start = (x, z);
                if (filled.Contains(start) || outside.Contains(start) || !seen.Add(start)) continue;
                var pocket = new HashSet<(int X, int Z)> { start };
                var walk = new Queue<(int X, int Z)>();
                walk.Enqueue(start);
                while (walk.Count > 0)
                {
                    var cell = walk.Dequeue();
                    foreach (var neighbour in Cells.N4(cell))
                        if (Inside(neighbour.Item1, neighbour.Item2) && !filled.Contains(neighbour)
                            && !outside.Contains(neighbour) && seen.Add(neighbour))
                        { pocket.Add(neighbour); walk.Enqueue(neighbour); }
                }
                pockets.Add(pocket);
            }
        return pockets;
    }
}
