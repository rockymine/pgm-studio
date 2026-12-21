using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>How far a subject reaches in space, read off the blocks the record says it owns.</summary>
public static class Extent
{
    /// <summary>The smallest box holding every block of the subject, or null where it owns none.</summary>
    public static BlockCuboid? Box(WorldProvenance record, Subject subject)
    {
        var blocks = subject.BlocksIn(record);
        if (blocks.Count == 0) return null;
        return BlockCuboid.FromLast(blocks.Keys.Min(cell => cell.X), blocks.Values.Min(courses => courses.Lowest),
            blocks.Keys.Min(cell => cell.Z), blocks.Keys.Max(cell => cell.X), blocks.Values.Max(courses => courses.Highest),
            blocks.Keys.Max(cell => cell.Z));
    }

    /// <summary>How far a build zone reaches across the front between two teams' things, or null where nothing reads.</summary>
    public static ZoneFront.Reading? Front(VoxelWorld world, WorldProvenance record, IReadOnlySet<(int X, int Z)> zone,
        IReadOnlyList<(double X, double Z)> first, IReadOnlyList<(double X, double Z)> second, int floor = 0) =>
        ZoneFront.Read(GridOf(world, record, zone, floor), first, second);

    /// <summary>Whether a column is void: no block at the floor course and no ground block from it up.</summary>
    /// <param name="floor">The floor course, or a stated kill height.</param>
    public static bool Void(VoxelWorld world, WorldProvenance record, int x, int z, int floor = 0) =>
        world.GetBlock(x, floor, z).Id == Blocks.Air
        && !record.StackAt(x, z).Any(claim => claim.OfTheGround && claim.Courses is { IsEmpty: false } held && held.Highest >= floor);

    /// <summary>Each face of a room, north, east, south, west, with the share of its columns meeting the void within reach.</summary>
    /// <param name="isVoid">Whether a column holds nothing a player stands on.</param>
    public static IReadOnlyList<(Side Side, double Share)> Faces(ColumnRect room, int reach, Func<int, int, bool> isVoid) =>
    [
        .. new[] { Side.North, Side.East, Side.South, Side.West }.Select(side =>
        {
            var along = Columns.Of(room.Strip(side, reach)).GroupBy(column => side.AlongX() ? column.X : column.Z).ToList();
            var meet = along.Count(line => line.Any(column => isVoid(column.X, column.Z)));
            return (side, Math.Round((double)meet / along.Count, 2));
        }),
    ];

    /// <summary>The columns of <paramref name="world"/> and <paramref name="zone"/> as the front reads them.</summary>
    public static ZoneFront.Grid GridOf(VoxelWorld world, WorldProvenance record, IReadOnlySet<(int X, int Z)> zone, int floor = 0)
    {
        var chunks = world.ChunkCoords.ToList();
        var xs = chunks.SelectMany(chunk => new[] { chunk.Cx * 16, chunk.Cx * 16 + 15 }).Concat(zone.Select(cell => cell.X)).ToList();
        var zs = chunks.SelectMany(chunk => new[] { chunk.Cz * 16, chunk.Cz * 16 + 15 }).Concat(zone.Select(cell => cell.Z)).ToList();
        if (xs.Count == 0) return new ZoneFront.Grid(0, 0, 0, 0, [], []);
        int minX = xs.Min(), minZ = zs.Min(), width = xs.Max() - minX + 1, height = zs.Max() - minZ + 1;
        var isVoid = new bool[width * height];
        var inZone = new bool[width * height];
        for (var row = 0; row < height; row++)
            for (var column = 0; column < width; column++)
            {
                var index = row * width + column;
                isVoid[index] = Void(world, record, minX + column, minZ + row, floor);
                inZone[index] = zone.Contains((minX + column, minZ + row));
            }
        return new ZoneFront.Grid(minX, minZ, width, height, isVoid, inZone);
    }

    /// <summary>The columns a player may cross: ground, the build zone, and every void they enclose.</summary>
    public static HashSet<(int X, int Z)> Land(VoxelWorld world, WorldProvenance record, IReadOnlySet<(int X, int Z)> zone, int floor = 0)
    {
        var grid = GridOf(world, record, zone, floor);
        var land = Matching(grid, index => !grid.Void[index] || grid.Zone[index]);
        land.UnionWith(Enclosed(grid, land));
        return land;
    }

    /// <summary>Each piece of floor void that ground closes in on every side and that rings no ground.</summary>
    public static IReadOnlyList<List<(int X, int Z)>> Pits(VoxelWorld world, WorldProvenance record, int floor = 0)
    {
        var grid = GridOf(world, record, new HashSet<(int X, int Z)>(), floor);
        return
        [
            .. GridComponents.Label(Enclosed(grid, Matching(grid, index => !grid.Void[index])))
                .Where(pit => !Enclosed(grid, pit.ToHashSet()).Any()),
        ];
    }

    private static HashSet<(int X, int Z)> Matching(ZoneFront.Grid grid, Func<int, bool> counts)
    {
        var cells = new HashSet<(int X, int Z)>();
        for (var row = 0; row < grid.Height; row++)
            for (var column = 0; column < grid.Width; column++)
                if (counts(row * grid.Width + column)) cells.Add((grid.MinX + column, grid.MinZ + row));
        return cells;
    }

    private static IEnumerable<(int X, int Z)> Enclosed(ZoneFront.Grid grid, IReadOnlySet<(int X, int Z)> walls)
    {
        var open = new HashSet<(int, int)>();
        for (var x = grid.MinX - 1; x <= grid.MinX + grid.Width; x++)
            for (var z = grid.MinZ - 1; z <= grid.MinZ + grid.Height; z++)
                if (!walls.Contains((x, z))) open.Add((x, z));
        var outside = Cells.Flood([(grid.MinX - 1, grid.MinZ - 1)], open);
        return open.Where(cell => !outside.Contains(cell)).ToList();
    }

    /// <summary>Per thing of <paramref name="layers"/>, the blocks it laid where an earlier claim held by <paramref name="under"/> stood.</summary>
    public static IReadOnlyDictionary<StampId, List<(int X, int Y, int Z)>> LaidOver(WorldProvenance record,
        IReadOnlySet<StampId> layers, Func<StampId, bool> under)
    {
        var holder = new Dictionary<(int X, int Y, int Z), StampId?>();
        var over = new Dictionary<StampId, List<(int X, int Y, int Z)>>();
        foreach (var step in record.Steps)
        {
            foreach (var (cell, removed) in step.Removed)
                foreach (var course in removed.Courses()) holder.Remove((cell.X, course, cell.Z));
            foreach (var (cell, stack) in step.Stacks)
                foreach (var claim in stack.Where(claim => claim.Courses is { IsEmpty: false }))
                    foreach (var course in claim.Courses!.Value.Courses())
                    {
                        var block = (cell.X, course, cell.Z);
                        if (claim.Owner is { } owner && layers.Contains(owner)
                            && holder.GetValueOrDefault(block) is { } before && before != owner && under(before))
                        {
                            if (!over.TryGetValue(owner, out var laid)) over[owner] = laid = [];
                            laid.Add(block);
                        }
                        holder[block] = claim.Owner;
                    }
        }
        return over;
    }

    /// <summary>At each station, the side of the largest square of land holding it, looked for within <paramref name="reach"/>.</summary>
    public static IReadOnlyList<int> Breadth(IReadOnlySet<(int X, int Z)> land, IReadOnlyList<(int X, int Z)> line, int reach)
    {
        var inset = Inset(land);
        return
        [
            .. line.Select(station =>
            {
                var widest = 0;
                for (var acrossX = -reach; acrossX <= reach; acrossX++)
                    for (var acrossZ = -reach; acrossZ <= reach; acrossZ++)
                        if (inset.TryGetValue((station.X + acrossX, station.Z + acrossZ), out var depth)
                            && Math.Max(Math.Abs(acrossX), Math.Abs(acrossZ)) <= depth - 1)
                            widest = Math.Max(widest, 2 * depth - 1);
                return widest;
            }),
        ];
    }

    private static Dictionary<(int X, int Z), int> Inset(IReadOnlySet<(int X, int Z)> land)
    {
        var inset = new Dictionary<(int X, int Z), int>();
        var queue = new Queue<(int X, int Z)>();
        foreach (var cell in land.Where(cell => Ring(cell).Any(near => !land.Contains(near))))
        {
            inset[cell] = 1;
            queue.Enqueue(cell);
        }
        while (queue.TryDequeue(out var cell))
            foreach (var near in Ring(cell).Where(near => land.Contains(near) && !inset.ContainsKey(near)))
            {
                inset[near] = inset[cell] + 1;
                queue.Enqueue(near);
            }
        return inset;
    }

    private static IEnumerable<(int X, int Z)> Ring((int X, int Z) cell) =>
        from acrossX in new[] { -1, 0, 1 } from acrossZ in new[] { -1, 0, 1 }
        where acrossX != 0 || acrossZ != 0 select (cell.X + acrossX, cell.Z + acrossZ);
}
