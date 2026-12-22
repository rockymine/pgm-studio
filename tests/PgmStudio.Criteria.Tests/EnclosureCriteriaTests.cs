using PgmStudio.Measures;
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
        var empty = new PieceId(PieceKinds.Enclosure, "empty", 0);
        var housing = new PieceId(PieceKinds.Enclosure, "housing", 0);
        record.LayRect(0, 0, 9, 9, 20, 20, empty);
        record.LayRect(20, 0, 29, 9, 20, 20, housing);
        record.LayRect(23, 3, 26, 6, 1, 5, new PieceId(PieceKinds.WoolRoom, "room", 0));

        var faults = CriteriaCatalogue.Judge(new Space(record), EnclosureCriteria.All);

        await Assert.That(faults.Select(fault => fault.Subject)).IsEquivalentTo([new Subject(empty)]);
    }
}
