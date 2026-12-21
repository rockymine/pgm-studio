using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class AlignmentCriteriaTests
{
    private static readonly StampId Monument = new(ThingKinds.Destroyable, "monument", 0);

    private static IReadOnlyList<Judgement> Judge(int floorLast, int monumentX)
    {
        var record = new WorldProvenance();
        record.ClaimRect(0, 0, floorLast, floorLast, 0, 9);
        record.ClaimRect(-10, -10, 20, -1, 0, 4);
        record.Claim([(monumentX, monumentX)], RecordFixtures.Courses([(monumentX, monumentX)], 14, 16), Monument, ObjectiveStamper.BodyPart);
        var intent = new MapIntent { Destroyables = [new DestroyableIntent { Owner = "red", Stamp = Monument }] };
        return AlignmentCriteria.Judge(record, intent);
    }

    [Test]
    public async Task A_one_block_monument_on_an_even_floor_cannot_centre()
    {
        var faults = Judge(floorLast: 3, monumentX: 1);

        await Assert.That(faults.Select(fault => fault.Criterion)).IsEquivalentTo([AlignmentCriteria.GoalCentres]);
    }

    [Test]
    public async Task A_one_block_monument_on_an_odd_floor_is_judged_on_its_offset()
    {
        await Assert.That(Judge(floorLast: 4, monumentX: 2)).IsEmpty();
        await Assert.That(Judge(floorLast: 4, monumentX: 1).Select(fault => fault.Criterion))
            .IsEquivalentTo([AlignmentCriteria.GoalCentred]);
    }
}
