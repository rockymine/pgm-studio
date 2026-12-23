using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class VoidGoalCriteriaTests
{
    private static readonly PieceId Red = new(PieceKinds.Destroyable, "red", 0);

    // A monument of one column at 0,0 whose lowest block is `over` blocks of air over land that ends at y 9.
    private static IEnumerable<string> Broken(int over, params (int MinX, int MinZ, int MaxX, int MaxZ)[] land) => Broken(new WorldProvenance(), over, land);

    private static IEnumerable<string> Broken(WorldProvenance record, int over, params (int MinX, int MinZ, int MaxX, int MaxZ)[] land)
    {
        var world = new VoxelWorld();
        foreach (var (x, z) in Subject.Columns(record, PieceKinds.Fluid)) world.SetBlock(x, 0, z, 9, 0);
        foreach (var (minX, minZ, maxX, maxZ) in land) record.LayRect(minX, minZ, maxX, maxZ, 0, 9);
        record.LayRect(0, 0, 0, 0, 10 + over, 12 + over, Red, StampParts.Body);
        var standing = new Standing(new MapIntent { Destroyables = [new DestroyableIntent { Owner = "red", Stamp = Red }] }, record);
        return Failing.Of(new Space(record, world, Standing: standing), VoidGoalCriteria.All).Select(fault => fault.Criterion.Name);
    }

    [Test]
    [Arguments(1, null)]
    [Arguments(5, null)]
    [Arguments(6, "goal beside land")]
    [Arguments(0, "goal clear of edge")]
    public async Task Land_on_two_sides_lies_1_to_5_blocks_off(int gap, string? broken)
    {
        await Assert.That(Broken(4, (-20, -10, -1 - gap, 10), (1 + gap, -10, 20, 10))).IsEquivalentTo(broken is null ? [] : new[] { broken });
    }

    [Test]
    public async Task Two_sides_at_a_corner_hold_a_goal_and_one_side_or_none_does_not()
    {
        await Assert.That(Broken(4, (-20, -20, -4, 20), (-20, -20, 20, -4))).IsEmpty();
        await Assert.That(Broken(4, (-20, -20, -4, 20))).IsEquivalentTo(["goal beside land"]);
        await Assert.That(Broken(4, (60, 60, 70, 70))).IsEquivalentTo(["goal beside land"]);
    }

    [Test]
    [Arguments(1, false)]
    [Arguments(2, true)]
    [Arguments(6, true)]
    [Arguments(7, false)]
    public async Task A_goal_over_the_void_floats_2_to_6_blocks_over_the_land_beside_it(int over, bool met)
    {
        await Assert.That(!Broken(over, (-20, -10, -4, 10), (4, -10, 20, 10)).Contains("goal over land beside")).IsEqualTo(met);
    }

    [Test]
    public async Task A_goal_over_land_is_not_asked()
    {
        await Assert.That(Broken(0, (-1, -1, 1, 1))).IsEmpty();
    }

    [Test]
    public async Task A_goal_over_a_fluid_at_the_bottom_is_judged_as_over_the_void()
    {
        var record = new WorldProvenance();
        record.LayRect(-3, -10, 3, 10, 0, 0, new PieceId(PieceKinds.Fluid, "lava", 0), StampParts.Body);
        await Assert.That(Broken(record, 4, (-20, -10, -4, 10))).IsEquivalentTo(["goal beside land"]);
    }
}
