using PgmStudio.Build.Composition.Derive;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>The board reading as regions: every <see cref="BoardRegions"/> word a sketch and its intent make, in blocks.</summary>
public static class BoardReading
{
    /// <summary>The regions of the board <paramref name="layoutJson"/> and <paramref name="intent"/> make, or null where the layout builds no ground.</summary>
    public static IReadOnlyList<BoardRegion>? Of(string layoutJson, MapIntent intent) =>
        Structure(layoutJson, intent) is { } board ? Regions(board, intent) : null;

    /// <summary>The structure the layout and the intent make, in cells of <paramref name="cell"/> blocks, or null.</summary>
    public static BoardStructure? Structure(string layoutJson, MapIntent intent, int cell = 1) =>
        SketchGround.Of(layoutJson, intent, cell) is { } ground ? Structure(ground) : null;

    /// <summary>The structure <paramref name="ground"/> makes, or null where it makes none.</summary>
    public static BoardStructure? Structure(BoardGround ground)
    {
        try { return BoardDeriver.Derive(ground); }
        catch (Exception fault) when (fault is ArgumentException or InvalidOperationException or KeyNotFoundException) { return null; }
    }

    /// <summary>What a criterion may read of the board the layout and the intent make, or null where they make none.</summary>
    public static Space? Space(string layoutJson, MapIntent intent, int cell = 1) =>
        Structure(layoutJson, intent, cell) is { } board ? Space(board, intent) : null;

    /// <summary>What a criterion may read of the board before anything is built: its intent, its flat ground and its regions.</summary>
    public static Space Space(BoardStructure board, MapIntent intent) =>
        new(new WorldProvenance(), Ground: WalkGround.Over(board.Filled.Keys.Concat(board.Build).ToHashSet(), board.Cell),
            Standing: Standing.Stated(intent), Mirror: intent.Symmetry, Board: Regions(board, intent));

    /// <summary>The regions <paramref name="board"/> names, by word in the order <see cref="BoardRegions.All"/> lists them.</summary>
    public static IReadOnlyList<BoardRegion> Regions(BoardStructure board, MapIntent intent)
    {
        var owners = Owners(intent);
        var images = intent.Spawns.ToLookup(spawn => spawn.Stamp.Image, spawn => spawn.Team);
        var anchored = board.Islands.Select(island => Only(island.Select(cell => owners.GetValueOrDefault(board.Filled[cell].Owner)).OfType<string>())).ToList();
        string? TeamAt((int X, int Z) cell) => anchored[board.IslandOf[cell]] ?? Only(images[board.Filled[cell].K]) ?? Nearest(intent, cell, board.Cell);
        string? TeamOf(IEnumerable<(int, int)> cells) => Only(cells.Select(TeamAt).OfType<string>());

        var regions = new List<BoardRegion>();
        void Add(string word, string? team, IEnumerable<(int, int)> cells, IEnumerable<BlockEdge>? edges = null, IEnumerable<BlockEdge>? entered = null, int? number = null) =>
            regions.Add(new BoardRegion(word, number ?? regions.Count(region => region.Word == word) + 1, team,
                Blocks(cells, board.Cell), [.. (edges ?? []).SelectMany(edge => Blocks(edge, board.Cell))],
                entered is null ? null : [.. entered.SelectMany(edge => Blocks(edge, board.Cell))]));

        for (var island = 0; island < board.Islands.Count; island++)
            Add(BoardRegions.Island, anchored[island], board.Islands[island]);
        for (var island = 0; island < board.Islands.Count; island++)
            if (board.Stones[island] is not StoneReach.NoStone and var reach)
                Add(BoardRegions.SteppingStone, reach == StoneReach.OneTeam ? TeamOf(board.Islands[island]) : null, board.Islands[island]);
        foreach (var front in board.Fronts)
            Add(BoardRegions.FrontLine, TeamOf(front.Select(edge => ((int, int))edge.Inside)), front.Select(edge => ((int, int))edge.Inside), front);

        var joining = board.Zones.Where(zone => zone.Joins == ZoneJoin.Teams).ToList();
        for (var index = 0; index < joining.Count; index++)
        {
            var (zone, number) = (joining[index], index + 1);
            foreach (var team in LandBeside(board, zone.Cells, zone.Owned).GroupBy(edge => TeamAt(edge.Inside)))
                Add(BoardRegions.Crossing, team.Key, team.Select(edge => ((int, int))edge.Inside), team, number: number);
        }

        foreach (var room in board.WoolRooms.Where(room => room.Cells.Any(board.Filled.ContainsKey)))
        {
            var owner = owners.GetValueOrDefault(board.Filled[room.Cells.First(board.Filled.ContainsKey)].Owner);
            foreach (var (lane, door, entered) in Lanes(board, intent, room, owner))
                Add(BoardRegions.Lane, owner, lane.Select(cell => ((int, int))cell), door, entered);
        }
        foreach (var zone in board.Zones.Where(zone => zone.Joins == ZoneJoin.OwnSide))
            Add(BoardRegions.IsolationCut, TeamOf(LandBeside(board, zone.Cells, zone.Owned).Select(edge => ((int, int))edge.Inside)), zone.Cells);
        foreach (var hole in board.Holes)
            Add(BoardRegions.Hole, null, hole.Select(column => (column.X, column.Z)));
        if (joining.Count > 0)
            Add(BoardRegions.MiddleZone, null, joining.SelectMany(zone => zone.Cells));
        return regions;
    }

    private static IEnumerable<(Columns Lane, IEnumerable<BlockEdge> Door, IEnumerable<BlockEdge> Entered)> Lanes(BoardStructure board, MapIntent intent, BoardWoolRoom room, string? owner)
    {
        var cells = Set(room.Cells.Where(board.Filled.ContainsKey));
        var island = Set(board.Islands[board.IslandOf[cells.First()]].Where(cell => room.Walls?.Contains(cell) != true)).Reached(cells);
        Columns Spawns(Func<SpawnIntent, bool> of) =>
            Columns.Of(intent.Spawns.Where(of).Select(spawn => Column.CellHolding(spawn.Point.X, spawn.Point.Z, board.Cell)));
        var fronts = new[]
        {
            Set(board.Fronts.SelectMany(front => front).Select(edge => ((int, int))edge.Inside)).Intersect(island),
            Columns.Where(island.Bounds, cell => island.Contains(cell) && cell.Beside().Any(beside => board.Build.Contains(beside))),
            Spawns(spawn => spawn.Team != owner).Intersect(island),
        }.FirstOrDefault(found => !found.IsEmpty) ?? Columns.Empty;
        var others = Spawns(_ => true).Union(Set(board.WoolRooms.Where(other => other != room).SelectMany(other => other.Cells))).Except(cells);
        var lanes = WoolLane.Of(island, cells, fronts, others, board.Cell);
        var beyond = lanes.Aggregate(island, (land, lane) => land.Except(lane)).Except(cells);
        return lanes.Select(lane => (lane, BlockEdge.Leaving(lane, beside => !cells.Contains(beside)), BlockEdge.Leaving(lane, beside => !beyond.Contains(beside))));
    }

    private static List<BlockEdge> LandBeside(BoardStructure board, IEnumerable<(int, int)> zone, IReadOnlySet<int> islands) =>
    [
        .. BlockEdge.Leaving(zone.Select(cell => (Column)cell), beside => !board.IslandOf.TryGetValue(beside, out var island) || !islands.Contains(island))
            .Select(edge => new BlockEdge(edge.Outside, edge.Inside)),
    ];

    private static string? Only(IEnumerable<string> teams) => teams.Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToList() is [var only] ? only : null;

    private static string? Nearest(MapIntent intent, (int X, int Z) cell, int size) => Blocks([cell], size).Middle is var middle
        ? intent.Spawns.MinBy(spawn => middle.DistanceTo(Column.Holding(spawn.Point.X, spawn.Point.Z)))?.Team : null;

    private static Dictionary<string, string> Owners(MapIntent intent)
    {
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var spawn in intent.Spawns) owners.TryAdd(spawn.Id, spawn.Team);
        foreach (var wool in intent.Wools ?? []) owners.TryAdd(wool.Id, wool.Owner);
        return owners;
    }

    private static Columns Set(IEnumerable<(int X, int Z)> cells) => Columns.Of(cells.Select(cell => (Column)cell));

    private static Columns Blocks(IEnumerable<(int X, int Z)> cells, int size) =>
        Columns.Of(cells.SelectMany(cell => Columns.Of(ColumnRect.FromSize(cell.X, cell.Z, 1, 1).Scaled(size))));

    private static IEnumerable<BlockEdge> Blocks(BlockEdge edge, int size)
    {
        var outside = Blocks([edge.Outside], size);
        return BlockEdge.Leaving(Blocks([edge.Inside], size), beside => !outside.Contains(beside));
    }
}
