using PgmStudio.Minecraft.Movement;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class WoolRoomCriteriaTests
{
    private static readonly StampId Corner = new(ThingKinds.WoolRoom, "corner", 0);
    private static readonly StampId Inland = new(ThingKinds.WoolRoom, "inland", 0);

    [Test]
    public async Task A_room_inland_is_not_in_a_corner_and_one_with_a_strip_before_the_void_is_walked_round()
    {
        var record = new WorldProvenance();
        record.ClaimRect(-1, -1, 30, 10, 0, 9);
        record.ClaimRect(0, 0, 4, 4, 10, 13, Corner);
        record.ClaimRect(14, 2, 18, 6, 10, 13, Inland);
        var strip = Enumerable.Range(0, 5).Select(z => new WalkPlace(-1, z, 10)).ToHashSet();

        var faults = WoolRoomCriteria.Judge(record, strip);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Owner))).IsEquivalentTo(
            [(WoolRoomCriteria.WoolRoomNotWalkedRound, Corner.ToString()), (WoolRoomCriteria.WoolRoomInCorner, Inland.ToString())]);
    }
}
