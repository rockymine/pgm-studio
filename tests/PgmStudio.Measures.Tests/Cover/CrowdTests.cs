using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Measures.Tests;

public sealed class CrowdTests
{
    private const int Floor = 64;

    private static VoxelWorld World(IEnumerable<BlockPlace> blocks)
    {
        var world = new VoxelWorld();
        foreach (var (x, y, z) in blocks) world.SetBlock(x, y, z, Blocks.Stone);
        return world;
    }

    [Test]
    public async Task The_space_round_a_player_holds_the_wall_beside_and_never_the_ground_under()
    {
        var world = World(new ColumnRect(-8, -8, 9, 9).Box(Floor - 1, Floor - 1).Blocks().Concat(new ColumnRect(3, -8, 4, 9).Box(Floor, Floor).Blocks()));
        var crowd = Crowd.Round(world, new WalkPlace(0, 0, Floor));
        await Assert.That(crowd.Space).IsEqualTo(9 * 9 * 3);
        await Assert.That(crowd.Blocks).IsEquivalentTo(new ColumnRect(3, -4, 4, 5).Box(Floor, Floor).Blocks());
        await Assert.That(crowd.Share).IsEqualTo(9.0 / 243);
    }

    [Test]
    public async Task The_space_round_a_goal_leaves_its_own_blocks_out_and_reaches_its_top()
    {
        var goal = BlockCuboid.FromLast(0, Floor + 2, 0, 0, Floor + 3, 0);
        var crowd = Crowd.Round(World(goal.Blocks().Concat(new ColumnRect(4, 0, 5, 1).Box(Floor - 1, Floor + 9).Blocks())), goal, new WalkPlace(1, 0, Floor));
        await Assert.That(crowd.Space).IsEqualTo(9 * 9 * 4 - 2);
        await Assert.That(crowd.Blocks).IsEquivalentTo(new ColumnRect(4, 0, 5, 1).Box(Floor, Floor + 3).Blocks());
    }
}
