using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Geom;

namespace PgmStudio.Build.Composition.Derive;

/// <summary>Reads the structure of a board off its ground: islands, stones, zones, front lines, holes and the spaces between owners.</summary>
public static class BoardDeriver
{
    /// <summary>The structure of the board <paramref name="ground"/> makes.</summary>
    public static BoardStructure Derive(BoardGround ground)
    {
        var (filled, build) = (ground.Filled, ground.Build);
        var islands = PartsInOrder(filled.Keys);
        var islandOf = IndexOf(islands);
        var zones = PartsInOrder(build.Where(cell => !filled.ContainsKey(cell)));
        var routes = new Routes(ground, islands, [.. zones.Select(zone => (IReadOnlySet<int>)Beside(zone).Where(filled.ContainsKey).Select(cell => islandOf[cell]).ToHashSet())]);
        return new BoardStructure(ground.Cell, filled, build, islands, islandOf,
            [.. islands.Select((_, island) => routes.Stone(island))],
            [.. zones.Select((cells, zone) => new BoardZone(routes.Joins(zone), cells, routes.Owned(zone)))],
            ground.WoolRooms,
            Fronts(ground, islands.Count, islandOf, IndexOf(zones), routes),
            [.. Columns.Of(filled.Keys.Concat(build).Select(cell => (Column)cell)).Holes().OrderBy(hole => hole.Min(column => (column.X, column.Z)))],
            CompoundEdges.Classify(filled.Keys.ToHashSet(), filled.ToDictionary(entry => entry.Key, entry => entry.Value.Owner)).Spaces);
    }

    private static IReadOnlyList<IReadOnlyList<BlockEdge>> Fronts(BoardGround ground, int islands, Dictionary<(int, int), int> islandOf, Dictionary<(int, int), int> zoneOf, Routes routes)
    {
        var border = BlockEdge.Leaving(ground.Filled.Keys.Select(cell => (Column)cell), beside => ground.Filled.ContainsKey(beside)).ToList();
        var overVoid = new int[islands];
        foreach (var edge in border) overVoid[islandOf[edge.Inside]] += ground.Build.Contains(edge.Outside) ? -1 : 1;
        var facing = border.Where(edge => zoneOf.TryGetValue(edge.Outside, out var zone) && overVoid[islandOf[edge.Inside]] > 0 && routes.Joins(zone) != ZoneJoin.OwnSide).ToList();
        var order = facing.Select((edge, index) => (edge, index)).ToDictionary(entry => entry.edge, entry => entry.index);
        return [.. facing.GroupBy(edge => islandOf[edge.Inside]).SelectMany(BlockEdge.Chains).OrderBy(front => order[front[0]])];
    }

    private static IEnumerable<(int X, int Z)> Beside(IEnumerable<(int X, int Z)> cells) =>
        cells.SelectMany(cell => ((Column)cell).Beside()).Select(column => (column.X, column.Z));

    private static Dictionary<(int, int), int> IndexOf(IReadOnlyList<HashSet<(int X, int Z)>> parts) =>
        parts.SelectMany((part, index) => part.Select(cell => (cell, index))).ToDictionary(entry => entry.cell, entry => entry.index);

    private static List<HashSet<(int X, int Z)>> PartsInOrder(IEnumerable<(int X, int Z)> cells)
    {
        var order = new Dictionary<(int, int), int>();
        foreach (var cell in cells) order.TryAdd(cell, order.Count);
        return Columns.Of(order.Keys.Select(cell => (Column)cell)).Components()
            .Select(part =>
            {
                var first = part.Select(column => (column.X, column.Z)).MinBy(cell => order[cell]);
                return (First: order[first], Cells: new HashSet<(int, int)> { first }.Concat(part.Select(column => (column.X, column.Z))).ToHashSet());
            })
            .OrderBy(part => part.First).Select(part => part.Cells).ToList();
    }

    private sealed class Routes
    {
        private readonly IReadOnlyList<IReadOnlySet<int>> beside;
        private readonly int[] team;
        private readonly bool[] spawn, wool, captive;
        private readonly int[] route;

        public Routes(BoardGround ground, IReadOnlyList<HashSet<(int X, int Z)>> islands, IReadOnlyList<IReadOnlySet<int>> beside)
        {
            this.beside = beside;
            team = [.. islands.Select(island => ground.Filled[island.First()].K)];
            spawn = [.. islands.Select(island => island.Any(cell => ground.SpawnOwners.Contains(ground.Filled[cell].Owner)))];
            wool = [.. islands.Select(island => island.Any(cell => ground.WoolOwners.Contains(ground.Filled[cell].Owner)))];
            captive = [.. islands.Select((_, island) => beside.All(touched => !touched.Contains(island) || OneTeam(touched)))];
            route = [.. Enumerable.Range(0, islands.Count)];
            foreach (var joined in beside.Where(OneTeam).Select(touched => touched.Where(OnRoute).Select(island => route[island]).ToHashSet()).Where(joined => joined.Count > 1))
                for (var island = 0; island < route.Length; island++)
                    if (joined.Contains(route[island])) route[island] = joined.Min();
        }

        public StoneReach Stone(int island) =>
            Anchored(island) ? StoneReach.NoStone : captive[island] && Whole(island) ? StoneReach.OneTeam : StoneReach.Shared;

        public ZoneJoin Joins(int zone) =>
            OneTeam(beside[zone]) && beside[zone].All(OnRoute) && Whole(beside[zone].First()) ? ZoneJoin.OwnSide
            : Owned(zone).Select(island => team[island]).Distinct().Count() > 1 ? ZoneJoin.Teams
            : ZoneJoin.Neither;

        public IReadOnlySet<int> Owned(int zone) => beside[zone].Where(island => Stone(island) != StoneReach.Shared).ToHashSet();

        private bool Anchored(int island) => spawn[island] || wool[island];

        private bool OnRoute(int island) => captive[island] || Anchored(island);

        private bool OneTeam(IReadOnlySet<int> islands) => islands.Select(island => team[island]).Distinct().Count() == 1;

        private bool Whole(int island) => Held(spawn, island) && Held(wool, island);

        private bool Held(bool[] goal, int island) => Enumerable.Range(0, route.Length).Any(other => route[other] == route[island] && OnRoute(other) && goal[other]);
    }
}
