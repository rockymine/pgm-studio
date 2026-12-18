using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class PieceCriteriaTests
{
    private static readonly StampId Lintel = new(ThingKinds.Shape, "arch-lintel", 0);
    private static readonly StampId Stair = new(ThingKinds.Schematic, "obelisk", 0);
    private static readonly StampId Crown = new(ThingKinds.Tree, "oak", 0);

    private static (VoxelWorld World, WorldProvenance Record) Ground()
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        record.ClaimRect(-5, 0, 5, 0, 0, 3);
        for (var x = -5; x <= 5; x++)
            for (var y = 0; y <= 3; y++) world.SetBlock(x, y, 0, Blocks.Stone);
        return (world, record);
    }

    private static void Lay(VoxelWorld world, WorldProvenance record, int x, int y, StampId owner)
    {
        record.ClaimRect(x, 0, x, 0, y, y, owner);
        world.SetBlock(x, y, 0, Blocks.Stone);
    }

    [Test]
    public async Task A_lintel_resting_on_a_tree_floats_and_a_stair_beside_the_ground_meets_it_only_at_an_edge()
    {
        var (world, record) = Ground();
        Lay(world, record, 0, 7, Lintel);
        Lay(world, record, 0, 6, Crown);
        Lay(world, record, 6, 4, Stair);
        Lay(world, record, -1, 4, Stair);

        var faults = PieceCriteria.Judge(world, record);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Owner)))
            .IsEquivalentTo([(PieceCriteria.PieceHeld, Lintel.ToString()), (PieceCriteria.PieceMeetsByFace, Stair.ToString())]);
    }
}
