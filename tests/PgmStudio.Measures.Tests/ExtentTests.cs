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
}
