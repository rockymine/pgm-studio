using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Build.Composition.Evaluate.Terms;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The rules on the gaps, corners, rooms and build areas of the ground a sketch builds.</summary>
public static class SketchBoardCheck
{
    /// <summary>What the board the layout and the intent build breaks; nothing where it builds no ground.</summary>
    public static Findings Check(string layoutJson, MapIntent intent)
    {
        if (SketchGround.Of(layoutJson, intent) is not { } ground) return Findings.None;
        BoardStructure structure;
        try { structure = BoardDeriver.Derive(ground); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or KeyNotFoundException)
        { return Findings.None; }
        var rooms = ground.SpawnOwners.Concat(ground.WoolOwners).ToHashSet(StringComparer.Ordinal);
        var strait = (intent.Wools ?? []).Count > 0 && IntentCheck.Teams(intent) == 2;
        var zoneOf = new Dictionary<(int X, int Z), string>();
        foreach (var area in SketchGround.AuthoredAreas(intent))
            foreach (var cell in area.Cells())
                zoneOf.TryAdd(cell, area.Id);
        return new Findings([
            .. BoardEdges.Check(structure, rooms, strait), .. ZoneReach.Check(structure, zoneOf), .. Hops(structure),
            .. Corners(ground), .. RoomsAtSpawn(intent), .. BandNearWool(structure, intent), .. Zoneless(ground),
        ]);
    }

    private static IEnumerable<Finding> Zoneless(BoardGround ground) =>
        ground.Build.Count > 0 ? [] : [new Finding(LayoutRules.NoBuildRegion, "the map has no build area", Severity.Complaint)];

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
            .Select(spawn => (spawn.Id, spawn.Team, Room: spawn.Protection.Ground())).ToList();
        foreach (var wool in (intent.Wools ?? []).Where(wool => wool.Protection.Count > 0))
        {
            var room = wool.Protection.Ground();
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
            if (ShapeRelation.Of(band, wool.Protection.Ground()) is var relation && relation.NearerThan(BandWoolClearanceBlocks))
                yield return new Finding(LayoutRules.MidZoneNearWool,
                    $"the build band between the fronts comes {Wording.Count(relation.Gap, "block")} from the room of wool '{wool.Id}', "
                    + $"less than {BandWoolClearanceBlocks} blocks", Severity.Complaint, Subjects: [wool.Id],
                    Measured: new Measurement(relation.Gap, Low: BandWoolClearanceBlocks));
    }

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
