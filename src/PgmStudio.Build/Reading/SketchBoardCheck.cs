using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Build.Composition.Evaluate.Terms;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>
/// The rules a board's structure answers, read off the ground the sketch builds rather than the plan's
/// rectangles (<see cref="SketchGround"/>): a face's front line (<c>FR8</c>, <c>FR9</c>), the narrowest run of
/// each gap beside a goal, beside a team's own ground and in a plain hole (<c>WL12</c>, <c>WL20</c>,
/// <c>LN6</c>), the strait between the two teams of a wool board (<c>CT12</c>), a build area running past the
/// last ground it docks (<c>BZ9</c>), two parts of the ground meeting only at a corner (<c>PC-C</c>), a wool's
/// room against its own team's spawn room (<c>WL14</c>) or near the build band between the fronts (<c>BZ6</c>),
/// a board with no build area (<c>SP11</c>), a wool no capturing team's spawn can walk to (<c>PL9</c>) and one the front
/// line reaches only through a spawn's room (<c>SP1</c>). Each is the
/// rule the plan is asked under the same id, measured in blocks, and an owner it names is a group or a room.
/// </summary>
public static class SketchBoardCheck
{
    /// <summary>What the board the layout and the intent build breaks; nothing where it builds no ground.</summary>
    public static Findings Check(string layoutJson, MapIntent intent, SymmetryFrame? board = null)
    {
        if (SketchGround.Of(layoutJson, intent) is not { } ground) return Findings.None;
        BoardStructure structure;
        try { structure = BoardDeriver.Derive(ground); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or KeyNotFoundException)
        { return Findings.None; }
        var rooms = ground.SpawnOwners.Concat(ground.WoolOwners).ToHashSet(StringComparer.Ordinal);
        var strait = (intent.Wools ?? []).Count > 0 && IntentCheck.Teams(intent, board) == 2;
        var zoneOf = new Dictionary<(int X, int Z), string>();
        foreach (var area in SketchGround.AuthoredAreas(intent, board))
            foreach (var cell in area.Cells())
                zoneOf.TryAdd(cell, area.Id);
        return new Findings([
            .. BoardEdges.Check(structure, rooms, strait), .. ZoneReach.Check(structure, zoneOf), .. Hops(structure),
            .. Corners(ground), .. RoomsAtSpawn(intent), .. BandNearWool(structure, intent), .. Routes(ground, intent),
        ]);
    }

    // SP11, PL9 and SP1: the walks a match needs to a wool, over the ground and the build cells together. Every team but
    // the wool's owner captures it, so each of their spawns has to reach its room; and the front line — the ground
    // a build area meets, and the build cells themselves — has to reach it without passing through a spawn's room.
    private static IEnumerable<Finding> Routes(BoardGround ground, MapIntent intent)
    {
        var spawns = intent.Spawns.Where(spawn => spawn.Protection.Count > 0).ToList();
        var wools = (intent.Wools ?? []).Where(wool => wool.Protection.Count > 0).ToList();
        if (ground.Build.Count == 0)
            yield return new Finding(LayoutRules.NoBuildRegion, "the map has no build area", Severity.Complaint);
        if (spawns.Count == 0 || wools.Count == 0) yield break;

        var closure = ground.Filled.Keys.Concat(ground.Build).ToHashSet();
        var standable = Columns.Of(closure.Select(cell => (Column)cell));
        var reached = new Dictionary<string, Columns>(StringComparer.Ordinal);
        foreach (var spawn in spawns)
        {
            var seat = Column.Holding(spawn.Point.X, spawn.Point.Z).NearestWithin(2, standable.Contains);
            var walked = seat is { } from ? standable.Reached([from]) : Columns.Empty;
            reached[spawn.Team] = reached.GetValueOrDefault(spawn.Team, Columns.Empty).Union(walked);
        }

        // A wool's own room is where the walk ends, so it is open even where a spawn's room overlaps it.
        var spawnRooms = spawns.SelectMany(spawn => Region(spawn.Protection)).ToHashSet();
        var front = ground.Build.Concat(ground.Filled.Keys.Where(cell => ((Column)cell).Beside().Any(near => ground.Build.Contains(near))))
            .Where(cell => !spawnRooms.Contains(cell)).Select(cell => (Column)cell).ToList();

        foreach (var wool in wools)
        {
            var room = Region(wool.Protection).Where(closure.Contains).ToHashSet();
            foreach (var (team, walked) in reached.Where(entry => entry.Key != wool.Owner))
                if (!room.Any(cell => walked.Contains(cell)))
                    yield return new Finding(BoardRules.WoolUnreachable,
                        $"wool '{wool.Id}' of team '{wool.Owner}' has no route from the spawn of team '{team}'",
                        Subjects: [wool.Id]);
            if (ground.Build.Count == 0) continue;
            var walkable = Columns.Of(closure.Where(cell => !spawnRooms.Contains(cell) || room.Contains(cell)).Select(cell => (Column)cell)).Reached(front);
            if (!room.Any(cell => walkable.Contains(cell)))
                yield return new Finding(LayoutRules.SpawnOnWoolRoute,
                    $"wool '{wool.Id}' has no route from the front line that avoids the room of a spawn", Subjects: [wool.Id]);
        }
    }

    private static IEnumerable<(int, int)> Region(IEnumerable<Geom.Rectangle> rects) =>
        rects.SelectMany(rect => RegionSpan.Cells(rect).Select(cell => (cell.X, cell.Z)));

    // PC-C on the footprint: two parts of the ground, each four-connected, that meet where a column of one stands
    // diagonally beside a column of the other. Parts that met along an edge would be one part, so a diagonal
    // neighbour in another part is a touch at a corner and nothing more, and the corner is no way across.
    private static IEnumerable<Finding> Corners(BoardGround ground)
    {
        var parts = Columns.Of(ground.Filled.Keys.Select(column => (Column)column)).Components();
        var partOf = new Dictionary<Column, int>();
        for (var part = 0; part < parts.Count; part++)
            foreach (var column in parts[part]) partOf[column] = part;

        var met = new SortedDictionary<(int, int), (Column From, Column To)>();
        foreach (var (column, part) in partOf.OrderBy(entry => entry.Key.X).ThenBy(entry => entry.Key.Z))
            foreach (var near in column.Beside(Neighbours.Eight))
                if (partOf.TryGetValue(near, out var other) && other > part) met.TryAdd((part, other), (column, near));

        foreach (var ((first, second), (from, to)) in met)
        {
            var (sideA, sideB) = (Owners(ground, parts[first]), Owners(ground, parts[second]));
            yield return new Finding(BoardRules.CornerContact,
                $"ground {Wording.Ids(sideA)} and ground {Wording.Ids(sideB)} touch only at the corner between columns "
                + $"({from.X}, {from.Z}) and ({to.X}, {to.Z}) and share no edge",
                Severity.Complaint, Subjects: [.. sideA.Concat(sideB).Distinct()]);
        }
    }

    private static IReadOnlyList<string> Owners(BoardGround ground, Columns part) =>
        [.. part.Select(column => ground.Filled[(column.X, column.Z)].Owner).Distinct().Order(StringComparer.Ordinal)];

    // WL14 on the placed rooms: a wool's room sharing an edge with the room of a spawn of the team that owns it, at
    // any image. A room the wool's team defends from its doorstep is not attacked through a lane.
    private static IEnumerable<Finding> RoomsAtSpawn(MapIntent intent)
    {
        var spawns = intent.Spawns.Where(spawn => spawn.Protection.Count > 0)
            .Select(spawn => (spawn.Id, spawn.Team, Room: Room(spawn.Protection))).ToList();
        foreach (var wool in (intent.Wools ?? []).Where(wool => wool.Protection.Count > 0))
        {
            var room = Room(wool.Protection);
            foreach (var spawn in spawns.Where(spawn => spawn.Team == wool.Owner))
                if (ShapeRelation.Of(room, spawn.Room) is { SharesEdge: true } relation)
                    yield return new Finding(LayoutRules.WoolRoomTouchesSpawn,
                        $"the room of wool '{wool.Id}' shares {Wording.Count(relation.EdgeLength, "block")} of edge with the "
                        + $"room of spawn '{spawn.Id}' of its own team", Severity.Complaint, Subjects: [wool.Id, spawn.Id]);
        }
    }

    /// <summary>How near the build band between two fronts may come to a wool's room, in blocks.</summary>
    public const int BandWoolClearanceBlocks = 10;

    // BZ6 on the board: the build cells joining two fronts reaching nearer than BandWoolClearanceBlocks to a wool's
    // room at any image, which puts the room on the crossing rather than behind a lane.
    private static IEnumerable<Finding> BandNearWool(BoardStructure board, MapIntent intent)
    {
        var band = Columns.Of(board.BuildKindOf.Where(entry => entry.Value == "front-front").Select(entry => entry.Key).Select(column => (Column)column));
        if (band.IsEmpty) yield break;
        foreach (var wool in (intent.Wools ?? []).Where(wool => wool.Protection.Count > 0))
            if (ShapeRelation.Of(band, Room(wool.Protection)) is var relation && relation.NearerThan(BandWoolClearanceBlocks))
                yield return new Finding(LayoutRules.MidZoneNearWool,
                    $"the build band between the fronts comes {Wording.Count(relation.Gap, "block")} from the room of wool '{wool.Id}', "
                    + $"less than {BandWoolClearanceBlocks} blocks", Severity.Complaint, Subjects: [wool.Id],
                    Measured: new Measurement(relation.Gap, Low: BandWoolClearanceBlocks));
    }

    private static Columns Room(IReadOnlyCollection<Rectangle> protection) =>
        Columns.Of(protection.Select(RegionSpan.Blocks).ToList());

    // G5: the void between every two landmasses one build region touches, measured on the straight span between
    // their nearest cells, where that span runs inside the region and through no third landmass. A pair is asked
    // within the authored unit's ground: a gap between two teams' ground is CT12's strait, and one inside an
    // image repeats the unit's.
    private static IEnumerable<Finding> Hops(BoardStructure board)
    {
        int Team(int island) => board.Islands[island].GroupBy(cell => board.Filled[cell].K).MaxBy(group => group.Count())!.Key;

        var seen = new HashSet<(int, int)>();
        foreach (var region in Regions(board.Build))
        {
            var touching = new Dictionary<int, List<(int X, int Z)>>();
            foreach (var cell in region)
                foreach (var near in ((Column)cell).Beside().Append(cell))
                    if (board.IslandOf.TryGetValue(near, out var island) && board.Roles[island] != "decorative")
                        (touching.TryGetValue(island, out var edge) ? edge : touching[island] = []).Add(near);
            var islands = touching.Keys.Order().ToList();
            for (var i = 0; i < islands.Count; i++)
                for (var j = i + 1; j < islands.Count; j++)
                {
                    var (a, b) = (islands[i], islands[j]);
                    if (Team(a) != 0 || Team(b) != 0 || !seen.Add((a, b))) continue;
                    var (from, to, span) = Nearest(touching[a], touching[b]);
                    if (span == 0 || !Open(from, to, region, board.IslandOf, a, b)) continue;
                    if (span >= GapHopBand.MinHop && span <= GapHopBand.MaxHop) continue;
                    var (sideA, sideB) = (Ground(board, a), Ground(board, b));
                    yield return new Finding(LayoutRules.VoidHop,
                        $"ground {Wording.Ids(sideA)} and ground {Wording.Ids(sideB)} have a gap of {span} blocks between them, "
                        + (span < GapHopBand.MinHop ? $"less than {GapHopBand.MinHop} blocks" : $"more than {GapHopBand.MaxHop} blocks"),
                        Severity.Complaint, Subjects: [.. sideA.Concat(sideB).Distinct()]);
                }
        }
    }

    private static IReadOnlyList<string> Ground(BoardStructure board, int island) =>
        [.. board.Islands[island].Select(cell => board.Filled[cell].Owner).Distinct().Order(StringComparer.Ordinal)];

    // The buildable cells in four-connected groups.
    private static IEnumerable<HashSet<(int X, int Z)>> Regions(IReadOnlySet<(int, int)> build) =>
        Columns.Of(build.Select(column => (Column)column)).Components().Select(region => region.Select(cell => (cell.X, cell.Z)).ToHashSet());

    // The two cells, one of each side, with the least void between them: the cells clear on each axis, or where
    // both axes are clear, the diagonal they make.
    private static ((int X, int Z) From, (int X, int Z) To, int Span) Nearest(List<(int X, int Z)> sideA, List<(int X, int Z)> sideB)
    {
        var best = (From: sideA[0], To: sideB[0], Span: int.MaxValue);
        var targets = sideB.Distinct().ToList();
        foreach (var from in sideA.Distinct())
            foreach (var to in targets)
            {
                var gapX = Math.Max(0, Math.Abs(from.X - to.X) - 1);
                var gapZ = Math.Max(0, Math.Abs(from.Z - to.Z) - 1);
                var span = gapX == 0 ? gapZ : gapZ == 0 ? gapX : (int)Math.Round(Math.Sqrt(gapX * gapX + gapZ * gapZ));
                if (span < best.Span) best = (from, to, span);
            }
        return best;
    }

    // Whether the straight line between two cells' centres crosses only the region's cells and the two sides' own.
    private static bool Open((int X, int Z) from, (int X, int Z) to, HashSet<(int X, int Z)> region,
        Dictionary<(int, int), int> islandOf, int a, int b)
    {
        var steps = 4 * Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Z - from.Z));
        for (var step = 1; step < steps; step++)
        {
            var cell = ((int)Math.Floor(from.X + 0.5 + (to.X - from.X) * step / (double)steps),
                (int)Math.Floor(from.Z + 0.5 + (to.Z - from.Z) * step / (double)steps));
            if (islandOf.TryGetValue(cell, out var island)) { if (island != a && island != b) return false; continue; }
            if (!region.Contains(cell)) return false;
        }
        return true;
    }
}
