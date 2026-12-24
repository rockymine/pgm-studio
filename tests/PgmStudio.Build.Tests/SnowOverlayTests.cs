using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Overlay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Painting;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>The snow finish: snow lies on ground columns only, its surface stands at most one eighth over a
/// neighbour's unless its own ground stands higher, it falls to one eighth at its edge, no column holds more than two blocks of it, and it is
/// laid only above the snow line.</summary>
public sealed class SnowOverlayTests
{
    /// <summary>A 30 by 30 field of stone whose first air course is <paramref name="top"/>.</summary>
    private static (VoxelWorld World, Dictionary<Column, int> Ground) Field(Func<int, int, int> top)
    {
        var world = new VoxelWorld();
        var ground = new Dictionary<Column, int>();
        for (var x = 0; x < 30; x++)
            for (var z = 0; z < 30; z++)
            {
                ground[(x, z)] = top(x, z);
                for (var y = 0; y < top(x, z); y++) world.SetBlock(x, y, z, Blocks.Stone, 0);
            }
        return (world, ground);
    }

    private static int Eighths(VoxelWorld world, int x, int groundTop, int z)
    {
        var eighths = 0;
        for (var y = groundTop; y < VoxelWorld.MaxHeight; y++)
        {
            var (id, data) = world.GetBlock(x, y, z);
            if (id == Blocks.SnowBlock) eighths += 8;
            else if (id == Blocks.SnowLayer) return eighths + data + 1;
            else return eighths;
        }
        return eighths;
    }

    private static void Snow(VoxelWorld world, Dictionary<Column, int> ground, Func<Column, SnowFall?> fallOn, Func<Column, bool>? bare = null) =>
        OverlayOperations.Lay(world, new WorldProvenance(), SnowOverlay.Of(
            new Piece(new PieceId(PieceKinds.Snow, "alpine", 0), new Placement(default, Height.OnGround, Writes.Yield)), ground,
            SnowDepths.Of(ground, fallOn).Where(column => bare?.Invoke(column.Key) != false).ToDictionary()), new MaskSurroundings(world, (x, z) => (x, z)));

    [Test]
    public async Task The_snow_surface_steps_by_one_eighth_where_the_ground_does_not_and_ends_at_one_eighth()
    {
        var (world, ground) = Field((x, z) => x < 15 ? 10 : 11 + z / 10);
        var fall = new SnowFall { Depth = 8 };
        Snow(world, ground, cell => cell.X is >= 5 and < 25 ? fall : null);

        long Surface(int x, int z) => 8L * ground[(x, z)] + Eighths(world, x, ground[(x, z)], z);
        for (var x = 5; x < 25; x++)
            for (var z = 0; z < 30; z++)
            {
                await Assert.That(Eighths(world, x, ground[(x, z)], z)).IsBetween(1, SnowFall.Deepest);
                foreach (var (nx, nz) in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
                    if (nx is >= 5 and < 25 && nz is >= 0 and < 30)
                        await Assert.That(Surface(x, z)).IsLessThanOrEqualTo(Math.Max(Surface(nx, nz) + 1, 8L * ground[(x, z)] + 1));
            }
        await Assert.That(Eighths(world, 5, 10, 15)).IsEqualTo(1);
        await Assert.That(Eighths(world, 24, 12, 15)).IsEqualTo(1);
        await Assert.That(Eighths(world, 4, 10, 15)).IsEqualTo(0);
    }

    [Test]
    public async Task Snow_drifts_deeper_at_the_foot_of_a_step_and_never_past_two_blocks()
    {
        var (world, ground) = Field((x, _) => x < 15 ? 10 : 40);
        Snow(world, ground, _ => new SnowFall { Depth = 2, Reach = 6 });

        await Assert.That(Eighths(world, 14, 10, 15)).IsGreaterThan(Eighths(world, 8, 10, 15));
        for (var x = 0; x < 30; x++)
            await Assert.That(Eighths(world, x, ground[(x, 15)], 15)).IsLessThanOrEqualTo(SnowFall.Deepest);
    }

    [Test]
    public async Task A_column_that_is_not_ground_takes_no_snow_and_keeps_what_stands_on_it()
    {
        var (world, ground) = Field((_, _) => 10);
        world.SetBlock(12, 10, 12, Blocks.Log, 0);
        world.SetBlock(12, 11, 12, Blocks.Leaves, 0);
        Snow(world, ground, _ => new SnowFall(), cell => cell != (20, 20));

        await Assert.That(world.GetBlock(12, 10, 12).Id).IsEqualTo(Blocks.Log);
        await Assert.That(world.GetBlock(12, 12, 12).Id).IsEqualTo(Blocks.Air);
        await Assert.That(world.GetBlock(20, 10, 20).Id).IsEqualTo(Blocks.Air);
        await Assert.That(Eighths(world, 21, 10, 20)).IsGreaterThan(1).Because("a column that is not ground ends no snow");
    }

    [Test]
    public async Task Snow_lies_only_on_ground_at_or_over_the_snow_line()
    {
        var (world, ground) = Field((x, _) => 10 + x);
        Snow(world, ground, _ => new SnowFall { Above = 25, Reach = 0 });

        await Assert.That(Eighths(world, 15, 25, 10)).IsEqualTo(0).Because("its top course is y 24");
        await Assert.That(Eighths(world, 16, 26, 10)).IsGreaterThan(0);
    }
}
