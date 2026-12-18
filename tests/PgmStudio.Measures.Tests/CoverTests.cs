using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

public sealed class CoverTests
{
    private static readonly StampId Chest = new("chest", "red", 0);
    private static readonly StampId Roof = new("house", "hut", 0);

    [Test]
    public async Task A_roof_three_blocks_over_one_column_covers_it_and_leaves_the_other_open()
    {
        var record = SpaceFixtures.Record();
        record.ClaimRect(0, 0, 1, 0, 10, 10, Chest);
        record.ClaimRect(0, 0, 0, 0, 14, 14, Roof);

        var over = Cover.Over(new Space(record), Chest);

        await Assert.That(over[(0, 0)]).IsEqualTo(3);
        await Assert.That(over[(1, 0)]).IsNull();
        await Assert.That(Relations.OpenToTheSky(new Space(record), Chest)).IsTrue();
        record.ClaimRect(1, 0, 1, 0, 11, 11, Roof);
        await Assert.That(Relations.OpenToTheSky(new Space(record), Chest)).IsFalse();
    }
}
