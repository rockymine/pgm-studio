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
    public static ZoneFront.Reading? Front(VoxelWorld world, IReadOnlySet<(int X, int Z)> zone,
        IReadOnlyList<(double X, double Z)> first, IReadOnlyList<(double X, double Z)> second) =>
        ZoneFront.Read(GridOf(world, zone), first, second);

    /// <summary>The columns of <paramref name="world"/> and <paramref name="zone"/> as the front reads them.</summary>
    public static ZoneFront.Grid GridOf(VoxelWorld world, IReadOnlySet<(int X, int Z)> zone)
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
                isVoid[index] = world.GetBlock(minX + column, 0, minZ + row).Id == Blocks.Air;
                inZone[index] = zone.Contains((minX + column, minZ + row));
            }
        return new ZoneFront.Grid(minX, minZ, width, height, isVoid, inZone);
    }

    /// <summary>The columns a player may cross: ground, the build zone, and every void they enclose.</summary>
    public static HashSet<(int X, int Z)> Land(VoxelWorld world, IReadOnlySet<(int X, int Z)> zone)
    {
        var grid = GridOf(world, zone);
        var land = Matching(grid, index => !grid.Void[index] || grid.Zone[index]);
        land.UnionWith(Enclosed(grid, land));
        return land;
    }

    /// <summary>Each piece of floor void that ground closes in on every side and that rings no ground.</summary>
    public static IReadOnlyList<List<(int X, int Z)>> Pits(VoxelWorld world)
    {
        var grid = GridOf(world, new HashSet<(int X, int Z)>());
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
