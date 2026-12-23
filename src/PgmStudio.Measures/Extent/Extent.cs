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

    /// <summary>The most blocks a subject holds in one column.</summary>
    public static int Tallest(WorldProvenance record, Subject subject) => subject.BlocksIn(record).Values.Max(courses => courses.Count);

    /// <summary>The pieces that reach out of the world and so are not built, each with its first block outside.</summary>
    public static IReadOnlyList<(PieceId Piece, (int X, int Y, int Z) At)> Outside(WorldProvenance record) => record.OutsideTheWorld;

    /// <summary>The longest of a stated rectangle's three spans, in blocks.</summary>
    public static double Longest(StatedRect rect) => Math.Max(rect.Rect.LongSide, rect.Height);

    /// <summary>The longer side of a stated rectangle, in blocks.</summary>
    public static int Length(StatedRect rect) => rect.Rect.LongSide;

    /// <summary>The shorter side of a stated rectangle, in blocks.</summary>
    public static int Breadth(StatedRect rect) => rect.Rect.ShortSide;

    /// <summary>The height of a stated rectangle, in blocks.</summary>
    public static double Height(StatedRect rect) => rect.Height;

    /// <summary>The longest run of blocks of <paramref name="group"/> in each ground column that has one.</summary>
    public static IReadOnlyList<BlockRun> Runs(Space space, BlockGroup group) =>
        [.. space.Surface!.Keys.OrderBy(cell => cell.X).ThenBy(cell => cell.Z).Select(cell => Run(space.World!, cell.X, cell.Z, group)).OfType<BlockRun>()];

    /// <summary>The longest run of blocks of <paramref name="group"/> in one column, the lowest of equals, or null without one.</summary>
    public static BlockRun? Run(IBlockSource world, int x, int z, BlockGroup group)
    {
        var (run, longest) = (0, default(BlockRun?));
        for (var y = 0; y < VoxelWorld.MaxHeight; y++)
        {
            run = BlockRead.Of(world, x, y, z).Is(group) ? run + 1 : 0;
            if (run > (longest?.Count ?? 0)) longest = new(run, (x, y - run + 1, z));
        }
        return longest;
    }

    /// <summary>The subject's columns in the smallest rectangle round each piece of <paramref name="kind"/>.</summary>
    public static IReadOnlyDictionary<PieceId, List<(int X, int Z)>> Within(WorldProvenance record, Subject subject, string kind)
    {
        var own = subject.BlocksIn(record).Keys.Order().ToList();
        return Subject.Things(record, kind).Select(piece => (Piece: piece, Box: Box(record, piece)!.Value))
            .Select(room => (room.Piece, Cells: own.Where(cell => room.Box.Contains(cell.X, room.Box.MinY, cell.Z)).ToList()))
            .Where(room => room.Cells.Count > 0).ToDictionary(room => room.Piece, room => room.Cells);
    }

    /// <summary>The subject's columns that a piece of <paramref name="kind"/> holds with every column beside them.</summary>
    public static IReadOnlyDictionary<PieceId, List<(int X, int Z)>> Inside(WorldProvenance record, Subject subject, string kind)
    {
        return subject.BlocksIn(record).Keys.Order().Select(cell => (Cell: cell, Piece: At(cell)))
            .Where(shared => shared.Piece is not null && ((Column)shared.Cell).Beside().All(near => At(near) == shared.Piece))
            .GroupBy(shared => shared.Piece!.Value, shared => shared.Cell).ToDictionary(group => group.Key, group => group.ToList());

        PieceId? At((int X, int Z) cell) =>
            record.StackAt(cell.X, cell.Z).Select(held => (PieceId?)held.Piece).LastOrDefault(piece => piece?.Kind == kind);
    }

    /// <summary>How far a build zone reaches across the front between two teams' things, or null where nothing reads.</summary>
    public static ZoneFront.Reading? Front(VoxelWorld world, WorldProvenance record, IReadOnlySet<(int X, int Z)> zone,
        IReadOnlyList<(double X, double Z)> first, IReadOnlyList<(double X, double Z)> second, int floor = 0) =>
        ZoneFront.Read(GridOf(world, record, zone, floor), first, second);

    /// <summary>The courses of a column the record holds a block in, of the pieces <paramref name="counted"/> takes or of all.</summary>
    public static CourseSet Held(WorldProvenance record, int x, int z, Func<ColumnPiece, bool>? counted = null)
    {
        var courses = default(CourseSet);
        foreach (var held in record.StackAt(x, z))
            if (counted?.Invoke(held) != false) courses = courses.Union(held.Courses);
        return courses;
    }

    /// <summary>Whether the ground owns block x, y, z.</summary>
    public static bool OfTheGround(WorldProvenance record, int x, int y, int z) => record.BlockAt(x, y, z)?.Piece.OfTheGround == true;

    /// <summary>Whether a column is void: no block at the floor course and no ground block from it up.</summary>
    /// <param name="floor">The floor course, or a stated kill height.</param>
    public static bool Void(VoxelWorld world, WorldProvenance record, int x, int z, int floor = 0) =>
        BlockRead.Of(world, x, floor, z).IsAir && !(HeightDifference.Ground(record, x, z)?.Top >= floor);

    /// <summary>Whether a column of a built map is void from its floor course or kill height up.</summary>
    public static bool Void(Space space, Column column) => Void(space.World!, space.Record, column.X, column.Z, space.Zones.Floor);

    /// <summary>Whether a column of a built map is land with void on one of its four sides.</summary>
    public static bool Rim(Space space, Column column) => !Void(space, column) && column.Beside().Any(beside => Void(space, beside));

    /// <summary>How far out from a face the void starts for the face to be on it, in blocks.</summary>
    public const int FaceReach = 3;

    /// <summary>The least percent of a face's columns meeting the void for the face to be on it.</summary>
    public const int FacePercent = 50;

    /// <summary>Whether a face whose columns meet the void at this share is on the void.</summary>
    public static bool OnTheVoid(double share) => share * 100 >= FacePercent;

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
    public static Columns Land(VoxelWorld world, WorldProvenance record, IReadOnlySet<(int X, int Z)> zone, int floor = 0)
    {
        var grid = GridOf(world, record, zone, floor);
        return Matching(grid, index => !grid.Void[index] || grid.Zone[index]).Filled();
    }

    /// <summary>Each piece of floor void that ground closes in on every side and that rings no ground.</summary>
    public static IReadOnlyList<Columns> Pits(VoxelWorld world, WorldProvenance record, int floor = 0)
    {
        var grid = GridOf(world, record, new HashSet<(int X, int Z)>(), floor);
        return [.. Matching(grid, index => !grid.Void[index]).Holes().Where(pit => pit.Holes().Count == 0)];
    }

    private static Columns Matching(ZoneFront.Grid grid, Func<int, bool> counts)
    {
        var frame = ColumnRect.FromSize(grid.MinX, grid.MinZ, grid.Width, grid.Height);
        return Columns.Where(frame, column => counts((column.Z - frame.MinZ) * frame.Width + column.X - frame.MinX));
    }

    /// <summary>How many blocks of the box the <c>;</c> separated match <paramref name="materials"/> selects.</summary>
    public static int Selected(VoxelWorld world, BlockCuboid box, string materials)
    {
        var match = Blocks.Matching(materials);
        return box.Blocks().Count(block => BlockRead.Of(world, block.X, block.Y, block.Z) is var read && match.Selects(read.Id, read.Data));
    }

    /// <summary>At each station, the side of the largest square of land holding it, looked for within <paramref name="reach"/>.</summary>
    public static IReadOnlyList<int> Breadth(Columns land, IReadOnlyList<(int X, int Z)> line, int reach)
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

    private static Dictionary<(int X, int Z), int> Inset(Columns land)
    {
        var inset = new Dictionary<(int X, int Z), int>();
        var queue = new Queue<Column>();
        foreach (var cell in land.Where(cell => cell.Beside(Neighbours.Eight).Any(near => !land.Contains(near))))
        {
            inset[cell] = 1;
            queue.Enqueue(cell);
        }
        while (queue.TryDequeue(out var cell))
            foreach (var near in cell.Beside(Neighbours.Eight).Where(near => land.Contains(near) && !inset.ContainsKey(near)))
            {
                inset[near] = inset[cell] + 1;
                queue.Enqueue(near);
            }
        return inset;
    }
}
