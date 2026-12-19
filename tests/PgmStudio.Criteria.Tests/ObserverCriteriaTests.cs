using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class ObserverCriteriaTests
{
    private static void Stand(WorldProvenance record, StampId stand, int x, params (int X, int Z)[] holders)
    {
        record.Claim([(x, 0), (x + 1, 0)], new Dictionary<(int X, int Z), CourseSet>
            { [(x, 0)] = CourseSet.Span(30, 30), [(x + 1, 0)] = CourseSet.Span(30, 30) }, stand, ObserverStandStamper.FloorPart);
        var courses = holders.ToDictionary(cell => cell, _ => CourseSet.Span(31, 31));
        record.Claim(courses.Keys, courses, stand, ObserverStandStamper.HoldersPart);
    }

    [Test]
    public async Task A_stand_over_the_map_with_one_holder_fails_and_one_beside_it_or_with_two_passes()
    {
        var record = new WorldProvenance();
        record.ClaimRect(-20, -20, 20, 20, 0, 9);
        var lone = new StampId(ThingKinds.Observer, "lone", 0);
        var paired = new StampId(ThingKinds.Observer, "paired", 0);
        var beside = new StampId(ThingKinds.Observer, "beside", 0);
        Stand(record, lone, 0, (0, 1), (1, 1));
        Stand(record, paired, 10, (10, 1), (11, 1), (10, -1), (11, -1));
        Stand(record, beside, 40, (40, 1), (41, 1));

        var faults = ObserverCriteria.Judge(record);

        await Assert.That(faults.Select(fault => fault.Subject)).IsEquivalentTo([lone.ToString()]);
    }
}
