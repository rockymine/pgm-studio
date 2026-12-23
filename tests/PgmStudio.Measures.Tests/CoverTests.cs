using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

public sealed class CoverTests
{
    private static readonly PieceId Chest = new("chest", "red", 0);
    private static readonly PieceId Roof = new("house", "hut", 0);

    [Test]
    public async Task A_roof_three_blocks_over_one_column_covers_it_and_leaves_the_other_open()
    {
        var record = SpaceFixtures.Record();
        record.LayRect(0, 0, 1, 0, 10, 10, Chest);
        record.LayRect(0, 0, 0, 0, 14, 14, Roof);

        var over = Cover.Over(new Space(record), Chest);

        await Assert.That(over[(0, 0)]).IsEqualTo(3);
        await Assert.That(over[(1, 0)]).IsNull();
        await Assert.That(Relations.OpenToTheSky(new Space(record), Chest).Holds).IsTrue();
        record.LayRect(1, 0, 1, 0, 11, 11, Roof);
        await Assert.That(Relations.OpenToTheSky(new Space(record), Chest).Holds).IsFalse();
    }

    [Test]
    public async Task A_block_on_the_floor_faces_air_on_its_open_sides_and_never_below_the_world()
    {
        var world = new VoxelWorld();
        world.SetBlock(0, 0, 0, Blocks.Stone);
        world.SetBlock(1, 0, 0, Blocks.Stone);

        var open = Cover.Faces(world, 0, 0, 0, beside => beside.IsAir);

        await Assert.That(open).IsEquivalentTo(new BlockStep[] { new(-1, 0, 0), new(0, 1, 0), new(0, 0, 1), new(0, 0, -1) });
    }

    [Test]
    public async Task A_face_is_seen_past_air_water_glass_and_a_fence_and_not_past_stone_or_stairs()
    {
        var world = new VoxelWorld();
        world.SetBlock(1, 5, 0, Blocks.StationaryWater);
        world.SetBlock(-1, 5, 0, Blocks.Glass);
        world.SetBlock(0, 5, 1, Blocks.OakFence);
        world.SetBlock(0, 5, -1, Blocks.OakStairs);
        world.SetBlock(0, 4, 0, Blocks.Stone);

        await Assert.That(Cover.Seen(world, 0, 5, 0)).IsEquivalentTo(new BlockStep[] { new(1, 0, 0), new(-1, 0, 0), new(0, 0, 1), new(0, 1, 0) });
    }

    [Test]
    public async Task The_free_courses_over_and_under_a_cell_end_at_the_first_block_and_name_it()
    {
        var world = new VoxelWorld();
        world.SetBlock(0, 4, 0, Blocks.Stone);
        world.SetBlock(0, 7, 0, Blocks.Chest);
        world.SetBlock(0, 10, 0, Blocks.Glass);

        await Assert.That(Cover.FreeUnder(world, 0, 10, 0)).IsEqualTo(new FreeCourses(2, new BlockRead(Blocks.Chest, 0, (0, 7, 0))));
        await Assert.That(Cover.FreeUnder(world, 0, 10, 0, block => block.Id is Blocks.Air or Blocks.Chest))
            .IsEqualTo(new FreeCourses(5, new BlockRead(Blocks.Stone, 0, (0, 4, 0))));
        await Assert.That(Cover.FreeOver(world, 0, 4, 0).Count).IsEqualTo(2);
        await Assert.That(() => Cover.FreeOver(world, 0, -1, 0)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Free_courses_that_reach_the_end_of_the_world_end_at_no_block()
    {
        var world = new VoxelWorld();
        world.SetBlock(0, 4, 0, Blocks.Stone);

        await Assert.That(Cover.FreeUnder(world, 0, 4, 0)).IsEqualTo(new FreeCourses(4, null));
        await Assert.That(Cover.FreeOver(world, 0, 4, 0)).IsEqualTo(new FreeCourses(VoxelWorld.MaxHeight - 5, null));
    }

    [Test]
    public async Task The_block_over_and_the_block_under_are_the_ones_that_touch_and_air_past_the_world()
    {
        var world = new VoxelWorld();
        world.SetBlock(3, 0, 3, Blocks.Ice);
        world.SetBlock(3, 1, 3, Blocks.SnowBlock);

        await Assert.That(Cover.BlockOver(world, 3, 0, 3).Is(BlockGroups.Named(BlockGroups.Snow)!)).IsTrue();
        await Assert.That(Cover.BlockUnder(world, 3, 1, 3).Id).IsEqualTo(Blocks.Ice);
        await Assert.That(Cover.BlockUnder(world, 3, 0, 3).IsAir).IsTrue();
    }
}
