using PgmStudio.Geom;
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
    public static IReadOnlyList<(PieceId Piece, BlockPlace At)> Outside(WorldProvenance record) => record.OutsideTheWorld;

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
    public static IReadOnlyDictionary<PieceId, List<Column>> Within(WorldProvenance record, Subject subject, string kind)
    {
        var own = subject.BlocksIn(record).Keys.Order().ToList();
        return Subject.Pieces(record, kind).Select(piece => (Piece: piece, Box: Box(record, piece)!.Value))
            .Select(room => (room.Piece, Cells: own.Where(cell => room.Box.Contains(cell.X, room.Box.MinY, cell.Z)).ToList()))
            .Where(room => room.Cells.Count > 0).ToDictionary(room => room.Piece, room => room.Cells);
    }

    /// <summary>The subject's columns that a piece <paramref name="other"/> names holds with every column beside them.</summary>
    public static IReadOnlyDictionary<PieceId, List<Column>> Inside(WorldProvenance record, Subject subject, Other other)
    {
        return subject.BlocksIn(record).Keys.Order().Select(cell => (Cell: cell, Piece: At(cell)))
            .Where(shared => shared.Piece is not null && shared.Cell.Beside().All(near => At(near) == shared.Piece))
            .GroupBy(shared => shared.Piece!.Value, shared => shared.Cell).ToDictionary(group => group.Key, group => group.ToList());

        PieceId? At(Column cell) =>
            record.StackAt(cell.X, cell.Z).Select(held => (PieceId?)record.WholePieceOf(held.Piece)).LastOrDefault(piece => piece is { } held && other.Names(record, held));
    }

    /// <summary>How far a build zone reaches across the front between two teams' spawns and goals, or null where nothing reads.</summary>
    public static ZoneFront.Reading? Front(VoxelWorld world, WorldProvenance record, IReadOnlySet<Column> zone,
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

    /// <summary>Whether a column is void: nothing but zone water at the floor course, no ground block from it up.</summary>
    /// <param name="floor">The floor course, or a stated kill height.</param>
    public static bool Void(VoxelWorld world, WorldProvenance record, int x, int z, int floor = 0) =>
        (BlockRead.Of(world, x, floor, z).IsAir || Flooded(record, x, floor, z)) && !(HeightDifference.Ground(record, x, z)?.Top >= floor);

    /// <summary>Whether block x, y, z is the water of a build area.</summary>
    public static bool Flooded(WorldProvenance record, int x, int y, int z) => record.BlockAt(x, y, z)?.Piece.ZoneWater == true;

    /// <summary>Every column holding the water of a build area.</summary>
    public static Columns Flooded(WorldProvenance record) => Columns.Of(record.Every.Where(entry => entry.Held.Piece.ZoneWater).Select(entry => entry.Cell));

    /// <summary>Whether a column of a built map is void from its floor course or kill height up.</summary>
    public static bool Void(Space space, Column column) => Void(space.World!, space.Record, column.X, column.Z, space.Zones.Floor);

    /// <summary>Every column of a built map that is no void, from its floor course or kill height up.</summary>
    public static Columns Ground(Space space) => space.Once(nameof(Ground), () => Ground(space.World!, space.Record, space.Zones.Floor));

    /// <summary>Every column of <paramref name="world"/> that is no void from <paramref name="floor"/> up.</summary>
    public static Columns Ground(VoxelWorld world, WorldProvenance record, int floor)
    {
        var grid = GridOf(world, record, new HashSet<Column>(), floor);
        return Matching(grid, index => !grid.Void[index]);
    }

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
    public static ZoneFront.Grid GridOf(VoxelWorld world, WorldProvenance record, IReadOnlySet<Column> zone, int floor = 0)
    {
        var frame = (world.ChunkBounds is { } chunks ? ColumnRect.FromLast(chunks.MinX, chunks.MinZ, chunks.MaxX, chunks.MaxZ) : default)
            .Around(zone.Count == 0 ? default : ColumnRect.Around(zone));
        if (frame.IsEmpty) return new ZoneFront.Grid(0, 0, 0, 0, [], []);
        var isVoid = new bool[frame.Area];
        var inZone = new bool[frame.Area];
        foreach (var column in frame.Cells())
        {
            var index = frame.IndexOf(column);
            isVoid[index] = Void(world, record, column.X, column.Z, floor);
            inZone[index] = zone.Contains(column);
        }
        return new ZoneFront.Grid(frame.MinX, frame.MinZ, frame.Width, frame.Depth, isVoid, inZone);
    }

    /// <summary>The columns a player may cross: ground, the build zone, and every void they enclose.</summary>
    public static Columns Land(VoxelWorld world, WorldProvenance record, IReadOnlySet<Column> zone, int floor = 0)
    {
        var grid = GridOf(world, record, zone, floor);
        return Matching(grid, index => !grid.Void[index] || grid.Zone[index]).Filled();
    }

    /// <summary>Each piece of floor void that ground closes in on every side and that rings no ground.</summary>
    public static IReadOnlyList<Columns> Pits(VoxelWorld world, WorldProvenance record, int floor = 0) =>
        [.. Ground(world, record, floor).Holes().Where(pit => pit.Holes().Count == 0)];

    private static Columns Matching(ZoneFront.Grid grid, Func<int, bool> counts)
    {
        var frame = ColumnRect.FromSize(grid.MinX, grid.MinZ, grid.Width, grid.Height);
        return Columns.Where(frame, column => counts(frame.IndexOf(column)));
    }

    /// <summary>How many blocks of the box the <c>;</c> separated match <paramref name="materials"/> selects.</summary>
    public static int Selected(VoxelWorld world, BlockCuboid box, string materials)
    {
        var match = Blocks.Matching(materials);
        return BlockRead.Among(world, box.Blocks(), block => match.Selects(block.Id, block.Data)).Count;
    }

    /// <summary>At each station, the side of the largest square of land holding it, looked for within <paramref name="reach"/>.</summary>
    public static IReadOnlyList<int> Breadth(Columns land, IReadOnlyList<Column> line, int reach)
    {
        var inset = Inset(land);
        return
        [
            .. line.Select(station => station.Within(reach).Cells()
                .Select(middle => inset.TryGetValue(middle, out var depth) && station.StepsTo(middle) < depth ? 2 * depth - 1 : 0).Max()),
        ];
    }

    private static Dictionary<Column, int> Inset(Columns land)
    {
        var inset = new Dictionary<Column, int>();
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
