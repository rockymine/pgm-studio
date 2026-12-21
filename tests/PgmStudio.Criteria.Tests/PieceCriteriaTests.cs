using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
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

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject)))
            .IsEquivalentTo([(PieceCriteria.PieceHeld, Lintel.ToString()), (PieceCriteria.PieceMeetsByFace, Stair.ToString())]);
    }
}

public sealed class PieceTopReachedTests
{
    private static readonly StampId Plateau = new(ThingKinds.Shape, "plateau", 0);
    private static readonly StampId Ledge = new(ThingKinds.Shape, "ledge", 0);
    private static readonly StampId Isle = new(ThingKinds.Shape, "isle", 0);

    [Test]
    public async Task A_ledge_only_pillaring_reaches_fails_and_the_plateau_and_an_island_across_the_void_do_not()
    {
        var record = new WorldProvenance();
        record.ClaimRect(-5, -5, 5, 5, 0, 9, Plateau);
        record.ClaimRect(6, 0, 8, 2, 0, 19, Ledge);
        record.ClaimRect(20, 0, 22, 2, 0, 19, Isle);
        var places = new HashSet<WalkPlace>();
        for (var x = -5; x <= 5; x++)
            for (var z = -5; z <= 5; z++) places.Add(new WalkPlace(x, z, 10));
        foreach (var minX in new[] { 6, 20 })
            for (var x = minX; x <= minX + 2; x++)
                for (var z = 0; z <= 2; z++) places.Add(new WalkPlace(x, z, 20));
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-5, -5, 28, 11));

        var faults = PieceCriteria.Unreached(record, ground, OnFoot.FromSpawns([new Pt(0.5, 10, 0.5)], ground));

        await Assert.That(faults.Select(fault => fault.Subject)).IsEquivalentTo([Ledge.ToString()]);
    }
}
