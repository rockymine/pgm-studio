using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Geom;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class GroundCriteriaTests
{
    private static readonly PieceId Pad = new(PieceKinds.Shape, "pad", 0);

    private static (Dictionary<(int X, int Z), int> Surface, WorldProvenance Record, VoxelWorld World) Board(int padTop)
    {
        var (surface, record) = (new Dictionary<(int X, int Z), int>(), new WorldProvenance());
        record.LayRect(0, 0, 29, 29, 0, 9);
        for (var x = 0; x < 30; x++)
            for (var z = 0; z < 30; z++) surface[(x, z)] = 10;
        record.LayRect(10, 10, 19, 19, 10, padTop - 1, Pad);
        for (var x = 10; x <= 19; x++)
            for (var z = 10; z <= 19; z++) surface[(x, z)] = padTop;
        var world = new VoxelWorld();
        foreach (var ((x, z), top) in surface)
            for (var y = 0; y < top; y++) world.SetBlock(x, y, z, Blocks.Stone);
        return (surface, record, world);
    }

    [Test]
    public async Task A_pad_raised_five_over_level_ground_fails_both_and_names_the_pad()
    {
        var (surface, record, world) = Board(15);

        var faults = Failing.Of(new Space(record, world, Surface: surface), GroundCriteria.All);

        await Assert.That(faults.Select(fault => fault.Criterion).Distinct())
            .IsEquivalentTo([GroundCriteria.GroundJoinsWithoutLip, GroundCriteria.FlatJoinsLand]);
        await Assert.That(faults.Single(fault => fault.Criterion == GroundCriteria.GroundJoinsWithoutLip).Subject.ToString())
            .IsEqualTo(Pad.ToString());
    }

    [Test]
    public async Task A_pad_two_over_the_ground_is_climbed_and_fails_neither()
    {
        var (surface, record, world) = Board(12);

        await Assert.That(Failing.Of(new Space(record, world, Surface: surface), GroundCriteria.All)).IsEmpty();
    }
}
