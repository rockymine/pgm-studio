using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Measures.Tests;

public sealed class ColumnReadingTests
{
    [Test]
    public async Task The_top_of_a_column_is_its_highest_block_at_or_under_the_course_asked()
    {
        var world = Column((2, Blocks.Stone), (6, Blocks.Glass));

        await Assert.That(BlockRead.Top(world, 0, 0)).IsEqualTo(new BlockRead(Blocks.Glass, 0, (0, 6, 0)));
        await Assert.That(BlockRead.Top(world, 0, 0, from: 5)!.Value.At.Y).IsEqualTo(2);
        await Assert.That(BlockRead.Top(world, 0, 0, from: 1)).IsNull();
    }

    [Test]
    public async Task The_bottom_of_a_column_is_its_lowest_block_at_or_over_the_course_asked()
    {
        var world = Column((0, Blocks.Bedrock), (6, Blocks.Glass));

        await Assert.That(BlockRead.Bottom(world, 0, 0)).IsEqualTo(new BlockRead(Blocks.Bedrock, 0, (0, 0, 0)));
        await Assert.That(BlockRead.Bottom(world, 0, 0, from: 1)!.Value.At).IsEqualTo(new BlockPlace(0, 6, 0));
        await Assert.That(BlockRead.Bottom(world, 0, 0, from: 7)).IsNull();
    }

    [Test]
    public async Task The_longest_run_is_the_lowest_of_equals_and_a_gap_ends_it()
    {
        var snow = BlockGroups.Named(BlockGroups.Snow)!;
        var world = Column((1, Blocks.SnowBlock), (3, Blocks.SnowBlock), (4, Blocks.SnowBlock), (6, Blocks.SnowBlock), (7, Blocks.SnowBlock));

        await Assert.That(Extent.Run(world, 0, 0, snow)).IsEqualTo(new BlockRun(2, (0, 3, 0)));
        await Assert.That(Extent.Run(world, 1, 0, snow)).IsNull();
    }

    [Test]
    public async Task Still_water_answers_its_top_course_and_the_first_course_over_its_bed()
    {
        var world = Column((4, Blocks.Stone), (5, Blocks.StationaryWater), (6, Blocks.Water), (7, Blocks.StationaryWater));

        await Assert.That(StandingWater.In(world, 0, 5, 0)).IsEqualTo(new StandingWater(Surface: 7, Bed: 5));
        await Assert.That(StandingWater.BedUnder(world, 0, 5, 0)).IsEqualTo(5);
    }

    [Test]
    public async Task Still_lava_answers_its_bed_and_is_no_standing_water()
    {
        var world = Column((4, Blocks.Stone), (5, Blocks.StationaryLava), (6, Blocks.StationaryLava));

        await Assert.That(StandingWater.BedUnder(world, 0, 7, 0)).IsEqualTo(5);
        await Assert.That(StandingWater.In(world, 0, 7, 0)).IsNull();
    }

    [Test]
    public async Task Water_under_a_block_flowing_or_far_from_the_ground_is_no_standing_water()
    {
        var covered = Column((5, Blocks.StationaryWater), (6, Blocks.LilyPad));
        var flowing = Column((4, Blocks.Stone));
        flowing.SetBlock(0, 5, 0, Blocks.Water, 3);

        await Assert.That(StandingWater.In(covered, 0, 5, 0)).IsNull();
        await Assert.That(StandingWater.In(flowing, 0, 5, 0)).IsNull();
        await Assert.That(StandingWater.In(Column((5, Blocks.StationaryWater)), 0, 40, 0)).IsNull();
        await Assert.That(StandingWater.BedUnder(flowing, 0, 5, 0)).IsEqualTo(5);
    }

    private static VoxelWorld Column(params (int Y, int Id)[] blocks)
    {
        var world = new VoxelWorld();
        foreach (var (y, id) in blocks) world.SetBlock(0, y, 0, id);
        return world;
    }
}
