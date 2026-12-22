using PgmStudio.Minecraft.Palette;
namespace PgmStudio.Minecraft.Tests;

/// <summary>How the shape and material groupings of the catalogue agree with one another.</summary>
public sealed class BlockFamilyTests
{
    [Test]
    public async Task A_double_slab_is_never_a_slab()
    {
        // The confusion that has a visible consequence: a double slab ignores the half bit and renders as the
        // full cube, so a door head or a window band that accepted one would build a solid lintel.
        foreach (var id in Blocks.Ids(BlockTag.DoubleSlab))
        {
            await Assert.That(Blocks.Is(id, BlockTag.Slab)).IsFalse();
            await Assert.That(Blocks.Is(id, BlockTag.DoubleSlab)).IsTrue();
        }
    }

    [Test]
    public async Task Everything_thinner_than_its_block_reads_as_not_filling_its_cube()
    {
        foreach (var id in Blocks.Ids(BlockTag.Stair).Concat(Blocks.Ids(BlockTag.Slab)).Concat(Blocks.Ids(BlockTag.Pane)))
            await Assert.That(Blocks.Is(id, BlockTag.Full)).IsFalse();
    }

    [Test]
    public async Task A_double_slab_fills_its_cube_where_a_single_one_does_not()
        => await Assert.That(Blocks.Ids(BlockTag.DoubleSlab).All(id => Blocks.Is(id, BlockTag.Full))).IsTrue();

    [Test]
    public async Task Wood_and_leaves_are_the_tree_role_and_are_not_each_other()
    {
        foreach (var id in Blocks.Ids(BlockTag.Log).Concat(Blocks.Ids(BlockTag.Leaves)))
            await Assert.That(Blocks.Is(id, BlockTag.Tree)).IsTrue();

        await Assert.That(Blocks.Ids(BlockTag.Log).Any(id => Blocks.Is(id, BlockTag.Leaves))).IsFalse();
    }

    [Test]
    public async Task A_pass_reading_a_build_looks_through_a_leaf_and_never_through_a_log()
    {
        // The one asymmetry the two families exist to keep: a corner post is a log, so a roof finder that saw
        // through logs would lose the measure telling a framed house from a shed.
        await Assert.That(Blocks.Ids(BlockTag.Leaves).All(id => Blocks.Is(id, BlockTag.SeenThrough))).IsTrue();
        await Assert.That(Blocks.Ids(BlockTag.Log).Any(id => Blocks.Is(id, BlockTag.SeenThrough))).IsFalse();
    }

    [Test]
    public async Task Soil_is_terrain_and_never_a_built_surface()
    {
        // What the roof rule rests on: soil is what a building stands on, so none of it may also read as the
        // material signature of something built.
        await Assert.That(Blocks.Ids(BlockTag.Soil).Any(id => Blocks.Is(id, BlockTag.Built))).IsFalse();
        await Assert.That(Blocks.Ids(BlockTag.Soil).All(Blocks.IsNaturalGround)).IsTrue();
    }

    [Test]
    public async Task Soil_and_natural_ground_answer_different_questions()
    {
        // The pair IsSoil / IsNaturalGround. Soil is a closed list of six; natural
        // ground is everything left after built, liquid, log and grown are taken away — so stone is one and not
        // the other, which is exactly the difference a caller could not see at the call site.
        await Assert.That(Blocks.IsNaturalGround(Blocks.Stone)).IsTrue();
        await Assert.That(Blocks.Is(Blocks.Stone, BlockTag.Soil)).IsFalse();
    }
}
