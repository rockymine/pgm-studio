using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class EnclosureCriteriaTests
{
    [Test]
    public async Task An_enclosure_holding_no_objective_fails_and_one_over_a_wool_room_passes()
    {
        var record = new WorldProvenance();
        var empty = new StampId(ThingKinds.Enclosure, "empty", 0);
        var housing = new StampId(ThingKinds.Enclosure, "housing", 0);
        record.ClaimRect(0, 0, 9, 9, 20, 20, empty);
        record.ClaimRect(20, 0, 29, 9, 20, 20, housing);
        record.ClaimRect(23, 3, 26, 6, 1, 5, new StampId(ThingKinds.WoolRoom, "room", 0));

        var faults = EnclosureCriteria.Judge(record);

        await Assert.That(faults.Select(fault => fault.Subject)).IsEquivalentTo([empty.ToString()]);
    }
}
