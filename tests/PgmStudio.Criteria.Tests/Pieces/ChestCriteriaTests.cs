using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Chests;
using PgmStudio.Build;
using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Measures;
using PgmStudio.Build.Lay;
using PgmStudio.Minecraft.Anvil;

namespace PgmStudio.Criteria.Tests;

public sealed class ChestCriteriaTests
{
    [Test]
    public async Task An_empty_chest_is_not_filled_and_one_holding_a_stack_is()
    {
        var world = new VoxelWorld();
        world.AddTileEntity(0, 0, BlockTiles.Chest(0, 5, 0, []));
        world.AddTileEntity(4, 0, BlockTiles.Chest(4, 5, 0, [(0, BlockTiles.Item("minecraft:planks", 16))]));

        var faults = Failing.Of(new Space(new WorldProvenance(), world), ChestCriteria.All);

        await Assert.That(faults.Select(fault => fault.Where[0])).IsEquivalentTo(new BlockPlace[] { (0, 5, 0) });
    }
}
