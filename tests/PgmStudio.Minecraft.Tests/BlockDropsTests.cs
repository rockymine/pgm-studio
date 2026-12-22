using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>
/// What a broken block leaves in an inventory that builds nothing (<see cref="Blocks"/>): every non-full block
/// and every item that is not a block, never a full block dropping itself.
/// </summary>
public sealed class BlockDropsTests
{
    /// <summary>The non-full blocks that yield no item here: fire, piston heads and the moving piece, a cake, the
    /// end portal and its frame and the dragon egg drop nothing, and an ender chest drops obsidian, a full
    /// block.</summary>
    private static readonly HashSet<int> Dropless = [34, 36, 51, 92, 119, 120, 122, 130];

    [Test]
    public async Task A_full_block_dropping_itself_builds()
    {
        // stone, grass, dirt, cobblestone, planks, log, wool, sandstone, stone brick, double slab
        foreach (var id in new[] { 1, 2, 3, 4, 5, 17, 35, 24, 98, 43 })
            await Assert.That(Blocks.NonBuildingDrops([id]).Any()).IsFalse();
    }

    [Test]
    public async Task Every_non_full_block_drops_itself_unless_it_drops_nothing()
    {
        var missing = Enumerable.Range(1, 197)
            .Where(id => !Blocks.Is(id, BlockTag.Full) && !Blocks.Is(id, BlockTag.Liquid) && !Dropless.Contains(id))
            .Where(id => !Blocks.NonBuildingDrops([id]).Any())
            .ToList();
        await Assert.That(missing).IsEmpty();
    }

    [Test]
    public async Task A_full_block_dropping_an_item_yields_the_item()
    {
        await Assert.That(Blocks.NonBuildingDrops([13])).IsEquivalentTo(new[] { "flint" });           // gravel
        await Assert.That(Blocks.NonBuildingDrops([18])).IsEquivalentTo(new[] { "sapling", "apple" }); // oak leaves
        await Assert.That(Blocks.NonBuildingDrops([73])).IsEquivalentTo(new[] { "redstone" });         // redstone ore
    }

    [Test]
    public async Task A_world_lists_each_item_once()
    {
        // tall grass and wheat both drop seeds; two signs, two diodes
        var drops = Blocks.NonBuildingDrops([31, 59, 63, 68, 93, 94, 1, 3]);
        await Assert.That(drops.Count).IsEqualTo(drops.Distinct().Count());
        await Assert.That(drops).Contains("seeds");
        await Assert.That(drops).Contains("sign");
        await Assert.That(drops).Contains("diode");
    }
}
