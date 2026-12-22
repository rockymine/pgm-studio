using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class ObserverCriteriaTests
{
    private static void Stand(WorldProvenance record, PieceId stand, int x, params (int X, int Z)[] holders)
    {
        record.Lay([(x, 0), (x + 1, 0)], 30, 30, stand, StampParts.Floor);
        record.Lay(holders, 31, 31, stand, StampParts.Holders);
    }

    [Test]
    public async Task A_stand_over_the_map_with_one_holder_fails_and_one_beside_it_or_with_two_passes()
    {
        var record = new WorldProvenance();
        record.LayRect(-20, -20, 20, 20, 0, 9);
        var lone = new PieceId(PieceKinds.Observer, "lone", 0);
        var paired = new PieceId(PieceKinds.Observer, "paired", 0);
        var beside = new PieceId(PieceKinds.Observer, "beside", 0);
        Stand(record, lone, 0, (0, 1), (1, 1));
        Stand(record, paired, 10, (10, 1), (11, 1), (10, -1), (11, -1));
        Stand(record, beside, 40, (40, 1), (41, 1));

        var faults = CriteriaCatalogue.Judge(new Space(record), ObserverCriteria.All);

        await Assert.That(faults.Select(fault => fault.Subject)).IsEquivalentTo([new Subject(lone)]);
    }
}
