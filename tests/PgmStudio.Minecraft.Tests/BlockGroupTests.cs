using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

public sealed class BlockGroupTests
{
    [Test]
    public async Task Every_group_is_named_once_and_answered_by_its_name()
    {
        await Assert.That(BlockGroups.All.Select(group => group.Name).Distinct().Count()).IsEqualTo(BlockGroups.All.Count);
        foreach (var group in BlockGroups.All)
        {
            await Assert.That(BlockGroups.Named(group.Name)).IsSameReferenceAs(group);
            await Assert.That(group.Blocks.All(block => group.Holds(block.Id, block.Data ?? 0))).IsTrue();
        }
        await Assert.That(BlockGroups.Named("no group")).IsNull();
    }

    [Test]
    public async Task A_block_named_without_data_belongs_in_every_variant_and_one_with_data_in_that_alone()
    {
        var soil = BlockGroups.Named(BlockGroups.RootingSoil)!;
        await Assert.That(new[] { (Blocks.Grass, 0), (Blocks.Dirt, 0), (Blocks.Dirt, 1), (Blocks.Dirt, 2) }.All(block => soil.Holds(block.Item1, block.Item2))).IsTrue();
        await Assert.That(new[] { Blocks.Sand, Blocks.Gravel, Blocks.Stone, Blocks.Mycelium }.Any(id => soil.Holds(id, 0))).IsFalse();

        await Assert.That(BlockGroups.ToneOf(Blocks.Dirt, 2)!.Holds(Blocks.Dirt, 0)).IsFalse();
        await Assert.That(BlockGroups.ToneOf(Blocks.Bedrock, 0)).IsNull();
    }

    [Test]
    public async Task Snow_may_lie_on_leaves_whole_blocks_and_snow_and_not_on_fluid_or_a_slab()
    {
        var carries = BlockGroups.Named(BlockGroups.CarriesSnow)!;
        await Assert.That(new[] { Blocks.Leaves, Blocks.Grass, Blocks.Stone, Blocks.SnowBlock }.All(id => carries.Holds(id, 0))).IsTrue();
        await Assert.That(new[] { Blocks.Air, Blocks.StationaryWater, Blocks.StationaryLava, Blocks.StoneSlab }.Any(id => carries.Holds(id, 0))).IsFalse();
        await Assert.That(carries.Holds(Blocks.SnowLayer, 0) && carries.Holds(Blocks.SnowLayer, 7)).IsTrue();
    }

    [Test]
    public async Task Water_and_lava_are_each_the_still_and_the_flowing_block_and_together_every_liquid()
    {
        BlockGroup water = BlockGroups.Named(BlockGroups.Water)!, lava = BlockGroups.Named(BlockGroups.Lava)!;
        await Assert.That(new[] { Blocks.Water, Blocks.StationaryWater }.All(id => water.Holds(id, 0) && water.Holds(id, 8))).IsTrue();
        await Assert.That(new[] { Blocks.Air, Blocks.Lava, Blocks.StationaryLava, Blocks.Ice }.Any(id => water.Holds(id, 0))).IsFalse();
        await Assert.That(water.Blocks.Concat(lava.Blocks).Select(block => block.Id)).IsEquivalentTo(Blocks.Ids(BlockTag.Liquid));
    }
}
