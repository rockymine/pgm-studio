using PgmStudio.Build.Composition.Derive;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>The board reading as regions: every <see cref="BoardRegions"/> word a sketch and its intent make, in blocks.</summary>
public static class BoardReading
{
    /// <summary>The regions of the board <paramref name="layoutJson"/> and <paramref name="intent"/> make, or null where the layout builds no ground.</summary>
    public static IReadOnlyList<BoardRegion>? Of(string layoutJson, MapIntent intent) =>
        SketchGround.Of(layoutJson, intent) is { } ground ? Regions(BoardDeriver.Derive(ground), intent) : null;

    /// <summary>What a criterion may read of the board before anything is built: its intent and its regions.</summary>
    public static Space Space(BoardStructure board, MapIntent intent) =>
        new(new WorldProvenance(), Standing: Standing.Stated(intent), Mirror: intent.Symmetry, Board: Regions(board, intent));

    /// <summary>The regions <paramref name="board"/> names, by word in the order <see cref="BoardRegions.All"/> lists them.</summary>
    public static IReadOnlyList<BoardRegion> Regions(BoardStructure board, MapIntent intent)
    {
        var owners = Owners(intent);
        var images = intent.Spawns.ToLookup(spawn => spawn.Stamp.Image, spawn => spawn.Team);
        var anchored = board.Islands.Select(island => Only(island.Select(cell => owners.GetValueOrDefault(board.Filled[cell].Owner)).OfType<string>())).ToList();
        string? TeamAt((int X, int Z) cell) => anchored[board.IslandOf[cell]] ?? Only(images[board.Filled[cell].K]) ?? Nearest(intent, cell, board.Cell);
        string? TeamOf(IEnumerable<(int, int)> cells) => Only(cells.Select(TeamAt).OfType<string>());

        var regions = new List<BoardRegion>();
        void Add(string word, string? team, IEnumerable<(int, int)> cells, IEnumerable<BlockEdge>? edges = null, int? number = null) =>
            regions.Add(new BoardRegion(word, number ?? regions.Count(region => region.Word == word) + 1, team,
                Blocks(cells, board.Cell), [.. (edges ?? []).SelectMany(edge => Blocks(edge, board.Cell))]));

        for (var island = 0; island < board.Islands.Count; island++)
            Add(BoardRegions.Island, anchored[island], board.Islands[island]);
        for (var island = 0; island < board.Islands.Count; island++)
            if (board.SteppingKind[island] is { Length: > 0 } reach)
                Add(BoardRegions.SteppingStone, reach == "team" ? TeamOf(board.Islands[island]) : null, board.Islands[island]);
        foreach (var run in board.FrontlineRuns)
            Add(BoardRegions.FrontLine, TeamOf(run.Edges.Select(edge => ((int, int))edge.Inside)), run.Edges.Select(edge => ((int, int))edge.Inside), run.Edges);

        var joining = board.Zones.Where(zone => zone.Kind == "front-front").ToList();
        for (var index = 0; index < joining.Count; index++)
        {
            var (zone, number) = (joining[index], index + 1);
            foreach (var team in LandBeside(board, zone.Cells, zone.Owned).GroupBy(edge => TeamAt(edge.Inside)))
                Add(BoardRegions.Crossing, team.Key, team.Select(edge => ((int, int))edge.Inside), team, number);
        }

        foreach (var (room, cells, mouth) in board.Lanes)
            Add(BoardRegions.Lane, owners.GetValueOrDefault(board.Filled[room.Cells.First()].Owner), cells, mouth);
        foreach (var zone in board.Zones.Where(zone => zone.Kind is "intra" or "self"))
            Add(BoardRegions.IsolationCut, TeamOf(LandBeside(board, zone.Cells, zone.Owned).Select(edge => ((int, int))edge.Inside)), zone.Cells);
        foreach (var hole in board.Voids)
            Add(BoardRegions.Hole, null, hole.Cells);
        if (joining.Count > 0)
            Add(BoardRegions.MiddleZone, null, joining.SelectMany(zone => zone.Cells));
        return regions;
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

    private static Columns Blocks(IEnumerable<(int X, int Z)> cells, int size) =>
        Columns.Of(cells.SelectMany(cell => Columns.Of(ColumnRect.FromSize(cell.X, cell.Z, 1, 1).Scaled(size))));

    private static IEnumerable<BlockEdge> Blocks(BlockEdge edge, int size)
    {
        var outside = Blocks([edge.Outside], size);
        return BlockEdge.Leaving(Blocks([edge.Inside], size), beside => !outside.Contains(beside));
    }
}
