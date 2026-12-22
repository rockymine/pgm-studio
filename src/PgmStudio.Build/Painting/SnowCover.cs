using PgmStudio.Build.Paint;
using PgmStudio.Build.Stamping;
using PgmStudio.Vocabulary;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Painting;

/// <summary>The snow a theme lays on its ground.</summary>
public sealed record SnowFall
{
    /// <summary>The snow line: the lowest y the ground's top course stands at to take snow. Absent is every column
    /// the theme paints.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Above { get; init; }

    /// <summary>How deep the snow lies over the smoothed ground, in eighths of a block, 1 to
    /// <see cref="SnowCover.Deepest"/>.</summary>
    public int Depth { get; init; } = 2;

    /// <summary>How many columns either side the ground is averaged over before the snow is laid on it; 0 lays it on
    /// the ground as it stands.</summary>
    public int Reach { get; init; } = 6;

    /// <summary>The masks of the columns the snow falls on.</summary>
    public IReadOnlyList<Mask> Masks() => Above is { } line ? [new HeightMask(From: line)] : [];
}

/// <summary>
/// The snow finish: snow laid on the ground columns whose theme states a <see cref="SnowFall"/>, after every
/// prop stands. The snow surface is the ground averaged over the theme's <see cref="SnowFall.Reach"/> plus its
/// <see cref="SnowFall.Depth"/>, so it drifts deeper at the foot of a step and thinner over its brow; the depth
/// changes by at most one eighth from a column to its neighbour and falls to one eighth at the snow's edge, and a
/// column holds at most <see cref="Deepest"/> eighths, two whole blocks.
/// </summary>
public static class SnowCover
{
    /// <summary>The deepest a column of snow lies, in eighths of a block: two whole blocks.</summary>
    public const int Deepest = 16;

    /// <summary>Lays each theme's snow on open ground as a piece of its own, answering how many columns took it.</summary>
    /// <param name="world">The world snowed on, in air alone.</param>
    /// <param name="record">The record its steps are appended to.</param>
    /// <param name="ground">The first air course over each ground column.</param>
    /// <param name="paintAt">What paints a column, whose theme states its snow.</param>
    /// <param name="isGround">Whether nothing was built or planted on a column.</param>
    public static int Lay(VoxelWorld world, WorldProvenance record, IReadOnlyDictionary<(int X, int Z), int> ground,
                          Func<int, int, CellPaint> paintAt, Func<int, int, bool> isGround)
    {
        var depths = Depths(ground, (x, z) => paintAt(x, z).Theme.Snow);
        var snow = new Laying(world);
        var covered = 0;
        foreach (var (cell, eighths) in depths)
        {
            if (!isGround(cell.X, cell.Z)) continue;
            var y = ground[cell];
            if (y <= 0 || y >= VoxelWorld.MaxHeight || world.GetBlock(cell.X, y - 1, cell.Z).Id is Blocks.Air
                    || Blocks.Is(world.GetBlock(cell.X, y - 1, cell.Z).Id, BlockTag.Liquid))
                continue;
            var laid = false;
            var piece = new PieceId(PieceKinds.Snow, paintAt(cell.X, cell.Z).Name, 0);
            for (var whole = eighths / 8; whole > 0 && y < VoxelWorld.MaxHeight; whole--, y++)
            {
                if (world.GetBlock(cell.X, y, cell.Z).Id != Blocks.Air) break;
                snow.Set(piece, cell.X, y, cell.Z, Blocks.SnowBlock);
                laid = true;
            }
            if (eighths % 8 is var part and > 0 && y < VoxelWorld.MaxHeight
                && world.GetBlock(cell.X, y, cell.Z).Id == Blocks.Air
                && (laid || eighths < 8))
            {
                snow.Set(piece, cell.X, y, cell.Z, Blocks.SnowLayer, part - 1);
                laid = true;
            }
            if (laid) covered++;
        }
        snow.Lay(record, BuildOperations.Overlay);
        return covered;
    }

    /// <summary>The eighths of snow each column the snow falls on takes: the theme's depth over the smoothed
    /// ground, held between one and <see cref="Deepest"/>, then lowered until its snow surface stands at most one
    /// eighth over each neighbour's, unless its own ground stands higher, and to one eighth beside a column the snow
    /// does not fall on.</summary>
    public static IReadOnlyDictionary<(int X, int Z), int> Depths(
        IReadOnlyDictionary<(int X, int Z), int> ground, Func<int, int, SnowFall?> snowAt)
    {
        var smoothed = new SmoothedGround(ground);
        var depths = new Dictionary<(int X, int Z), int>();
        foreach (var (cell, top) in ground)
        {
            if (snowAt(cell.X, cell.Z) is not { } fall || !Mask.AllHold(fall.Masks(), new MaskPosition(cell, cell, top - 1))) continue;
            var level = smoothed.Level(cell.X, cell.Z, fall.Reach) ?? top;
            var drift = (int)Math.Round((level - top) * 8, MidpointRounding.AwayFromZero);
            depths[cell] = Math.Clamp(drift + Math.Clamp(fall.Depth, 1, Deepest), 1, Deepest);
        }

        // The snow surface in eighths of a block; lowered in rising order, so each column is settled once the
        // lowest surface beside it is.
        long Surface((int X, int Z) cell) => 8L * ground[cell] + depths[cell];
        var queue = new PriorityQueue<(int X, int Z), long>();
        foreach (var cell in depths.Keys.ToList())
        {
            if (Neighbours(cell).Any(next => !depths.ContainsKey(next))) depths[cell] = 1;
            queue.Enqueue(cell, Surface(cell));
        }
        while (queue.TryDequeue(out var cell, out var surface))
        {
            if (surface != Surface(cell)) continue;
            foreach (var next in Neighbours(cell))
            {
                if (!depths.ContainsKey(next)) continue;
                var most = Math.Max(surface + 1 - 8L * ground[next], 1);
                if (depths[next] <= most) continue;
                depths[next] = (int)most;
                queue.Enqueue(next, Surface(next));
            }
        }
        return depths;
    }

    private static IEnumerable<(int X, int Z)> Neighbours((int X, int Z) cell)
    {
        yield return (cell.X + 1, cell.Z);
        yield return (cell.X - 1, cell.Z);
        yield return (cell.X, cell.Z + 1);
        yield return (cell.X, cell.Z - 1);
    }
}
