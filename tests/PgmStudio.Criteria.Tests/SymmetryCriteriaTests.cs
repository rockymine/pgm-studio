using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class SymmetryCriteriaTests
{
    [Test]
    public async Task A_hill_on_one_half_only_breaks_the_fold_and_a_mirrored_pair_holds_it()
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        for (var x = -10; x < 10; x++)
            for (var z = -10; z < 10; z++)
                world.SetBlock(x, 0, z, Blocks.Stone);
        record.LayRect(-10, -10, 9, 9, 0, 0);
        foreach (var x in new[] { -8, -7, -6, 5, 6, 7 })
            for (var z = 0; z < 3; z++) world.SetBlock(x, 1, z, Blocks.Stone);
        for (var x = -4; x < -1; x++)
            for (var z = 4; z < 8; z++) world.SetBlock(x, 1, z, Blocks.Stone);
        record.LayRect(-8, 0, 7, 7, 1, 1);
        var frame = new Fold(FoldMode.MirrorX);

        var faults = CriteriaCatalogue.Judge(new Space(record, world, Mirror: frame), SymmetryCriteria.All);

        await Assert.That(faults.Count).IsEqualTo(1);
        await Assert.That(faults[0].Where.All(block => block.X is >= -4 and < -1)).IsTrue();
    }
}
