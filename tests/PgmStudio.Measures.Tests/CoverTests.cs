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
        var world = new PgmStudio.Minecraft.Anvil.VoxelWorld();
        world.SetBlock(0, 0, 0, PgmStudio.Minecraft.Palette.Blocks.Stone);
        world.SetBlock(1, 0, 0, PgmStudio.Minecraft.Palette.Blocks.Stone);

        var open = Cover.Faces(world, 0, 0, 0, id => id == PgmStudio.Minecraft.Palette.Blocks.Air);

        await Assert.That(open).IsEquivalentTo(new[] { (-1, 0, 0), (0, 1, 0), (0, 0, 1), (0, 0, -1) });
    }

    [Test]
    public async Task A_face_is_seen_past_air_water_glass_and_a_fence_and_not_past_stone_or_stairs()
    {
        var world = new PgmStudio.Minecraft.Anvil.VoxelWorld();
        world.SetBlock(1, 5, 0, PgmStudio.Minecraft.Palette.Blocks.StationaryWater);
        world.SetBlock(-1, 5, 0, PgmStudio.Minecraft.Palette.Blocks.Glass);
        world.SetBlock(0, 5, 1, PgmStudio.Minecraft.Palette.Blocks.OakFence);
        world.SetBlock(0, 5, -1, PgmStudio.Minecraft.Palette.Blocks.OakStairs);
        world.SetBlock(0, 4, 0, PgmStudio.Minecraft.Palette.Blocks.Stone);

        await Assert.That(Cover.Seen(world, 0, 5, 0)).IsEquivalentTo(new[] { (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 1, 0) });
    }
}
