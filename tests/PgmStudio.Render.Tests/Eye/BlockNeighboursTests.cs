using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Eye;

namespace PgmStudio.Render.Tests.Eye;

/// <summary>What the blocks round a block decide of its shape.</summary>
public sealed class BlockNeighboursTests
{
    private static VoxelWorld World(params (int X, int Y, int Z, int Id, int Data)[] blocks)
    {
        var world = new VoxelWorld();
        foreach (var (x, y, z, id, data) in blocks) world.SetBlock(x, y, z, id, data);
        return world;
    }

    private static IReadOnlyDictionary<string, string>? Neighbours(VoxelWorld world, int id, int data) =>
        BlockNeighbours.Of(world, 1, 1, 1, id, data).Properties;

    private static string Word(VoxelWorld world, int id, int data, string property, int x = 1, int y = 1, int z = 1) =>
        BlockNeighbours.Of(world, x, y, z, id, data).Properties![property];

    [Test]
    public async Task A_fence_reaches_to_a_fence_and_a_full_block_and_not_to_air()
    {
        var world = World((1, 1, 1, Blocks.OakFence, 0), (2, 1, 1, Blocks.OakFence, 0), (1, 1, 2, Blocks.Stone, 0));

        await Assert.That(Word(world, Blocks.OakFence, 0, "east")).IsEqualTo("true");
        await Assert.That(Word(world, Blocks.OakFence, 0, "south")).IsEqualTo("true");
        await Assert.That(Word(world, Blocks.OakFence, 0, "north")).IsEqualTo("false");
    }

    [Test]
    [Arguments(Blocks.Pumpkin)]
    [Arguments(Blocks.JackOLantern)]
    [Arguments(Blocks.Melon)]
    public async Task A_fence_and_a_wall_do_not_reach_to_a_gourd(int gourd)
    {
        var world = World((1, 1, 1, Blocks.OakFence, 0), (2, 1, 1, gourd, 0));

        await Assert.That(Word(world, Blocks.OakFence, 0, "east")).IsEqualTo("false");
        await Assert.That(Word(world, Blocks.CobblestoneWall, 0, "east")).IsEqualTo("false");
    }

    [Test]
    public async Task A_stem_turns_to_its_fruit_only_once_grown()
    {
        var world = World((1, 1, 1, Blocks.PumpkinStem, 7), (2, 1, 1, Blocks.Pumpkin, 0));

        await Assert.That(Word(world, Blocks.PumpkinStem, 7, "facing")).IsEqualTo("east");
        await Assert.That(Neighbours(world, Blocks.PumpkinStem, 3)).IsNull();
    }

    [Test]
    public async Task A_straight_wall_under_air_has_no_post_and_a_corner_has_one()
    {
        var straight = World((1, 1, 1, Blocks.CobblestoneWall, 0), (0, 1, 1, Blocks.CobblestoneWall, 0),
            (2, 1, 1, Blocks.CobblestoneWall, 0));
        var corner = World((1, 1, 1, Blocks.CobblestoneWall, 0), (0, 1, 1, Blocks.CobblestoneWall, 0),
            (1, 1, 2, Blocks.CobblestoneWall, 0));

        await Assert.That(Word(straight, Blocks.CobblestoneWall, 0, "up")).IsEqualTo("false");
        await Assert.That(Word(corner, Blocks.CobblestoneWall, 0, "up")).IsEqualTo("true");
    }

    [Test]
    public async Task A_stair_meeting_a_stair_across_it_turns_the_corner()
    {
        var climbsEast = BlockGeometry.Stair(Side.East);
        var climbsSouth = BlockGeometry.Stair(Side.South);
        var world = World((1, 1, 1, Blocks.OakStairs, climbsEast), (2, 1, 1, Blocks.OakStairs, climbsSouth));

        await Assert.That(Word(world, Blocks.OakStairs, climbsEast, "shape")).IsEqualTo("outer_right");
    }

    [Test]
    public async Task A_door_half_reads_what_the_other_half_holds()
    {
        var world = World((1, 1, 1, Blocks.OakDoor, 2 | 4), (1, 2, 1, Blocks.OakDoor, 8 | 1));

        await Assert.That(Word(world, Blocks.OakDoor, 2 | 4, "hinge")).IsEqualTo("right");
        await Assert.That(Word(world, Blocks.OakDoor, 8 | 1, "open", y: 2)).IsEqualTo("true");
        await Assert.That(Word(world, Blocks.OakDoor, 8 | 1, "facing", y: 2)).IsEqualTo("west");
    }

    [Test]
    public async Task The_upper_half_of_a_double_plant_takes_the_kind_below()
    {
        var world = World((1, 1, 1, Blocks.DoublePlant, 4), (1, 2, 1, Blocks.DoublePlant, 8));

        await Assert.That(BlockNeighbours.Of(world, 1, 2, 1, Blocks.DoublePlant, 8).Data).IsEqualTo(12);
    }

    [Test]
    public async Task Redstone_dust_reaches_toward_dust_and_not_toward_air()
    {
        var world = World((1, 1, 1, Blocks.RedstoneWire, 0), (2, 1, 1, Blocks.RedstoneWire, 0));

        await Assert.That(Word(world, Blocks.RedstoneWire, 0, "east")).IsEqualTo("side");
        await Assert.That(Word(world, Blocks.RedstoneWire, 0, "west")).IsEqualTo("none");
    }

    [Test]
    public async Task A_block_nothing_beside_it_changes_asks_nothing()
    {
        var world = World((1, 1, 1, Blocks.Stone, 0));

        await Assert.That(BlockNeighbours.Of(world, 1, 1, 1, Blocks.Stone, 0).Properties).IsNull();
    }
}
