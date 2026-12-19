using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

public sealed class ExtentTests
{
    private static readonly StampId Chest = new("chest", "red", 0);

    [Test]
    public async Task A_thing_reaches_from_its_lowest_to_its_highest_block_and_nothing_owns_no_box()
    {
        var record = SpaceFixtures.Record();
        record.ClaimRect(2, 3, 4, 5, 10, 12, Chest);

        var box = Extent.Box(record, Chest);

        await Assert.That(box).IsNotNull();
        await Assert.That((box!.Value.MinX, box.Value.MinY, box.Value.MinZ, box.Value.LastX, box.Value.LastY, box.Value.LastZ))
            .IsEqualTo((2, 10, 3, 4, 12, 5));
        await Assert.That(Extent.Box(record, new StampId("chest", "blue", 0))).IsNull();
    }

    [Test]
    public async Task A_column_is_void_with_no_block_at_the_floor_and_no_ground_from_it_up()
    {
        var world = new PgmStudio.Minecraft.Anvil.VoxelWorld();
        var record = new WorldProvenance();
        record.ClaimRect(0, 0, 0, 0, 20, 22);
        record.ClaimRect(1, 0, 1, 0, 20, 22, Chest);
        record.ClaimRect(2, 0, 2, 0, 2, 4);

        await Assert.That(Extent.Void(world, record, 0, 0)).IsFalse();
        await Assert.That(Extent.Void(world, record, 1, 0)).IsTrue();
        await Assert.That(Extent.Void(world, record, 3, 0)).IsTrue();
        await Assert.That(Extent.Void(world, record, 2, 0)).IsFalse();
        await Assert.That(Extent.Void(world, record, 2, 0, floor: 10)).IsTrue();
    }
}
