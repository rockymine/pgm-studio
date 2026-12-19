using PgmStudio.Build.Dressing;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class PathCriteriaTests
{
    private static readonly StampId Level = new(ThingKinds.Stroke, "level", 0);
    private static readonly StampId Hillside = new(ThingKinds.Stroke, "hillside", 0);

    [Test]
    public async Task A_path_along_a_hillside_tilts_and_one_stepping_down_a_ledge_is_not_walked()
    {
        var record = new WorldProvenance();
        for (var z = -6; z <= 6; z++) record.ClaimRect(0, z, 19, z, 0, 9 + Math.Max(0, z) * 2);
        record.ClaimRect(0, -6, 9, -6, 10, 11);
        record.ClaimRect(0, -6, 9, -6, 12, 12, Level);
        record.ClaimRect(10, -6, 19, -6, 10, 10, Level);
        record.ClaimRect(0, 0, 19, 0, 10, 10, Hillside);
        var level = new StrokeRoute(Level, true, [.. Enumerable.Range(0, 20).Select(x => (x, -6))]);
        var hillside = new StrokeRoute(Hillside, true, [.. Enumerable.Range(0, 20).Select(x => (x, 0))]);

        var faults = PathCriteria.Judge(record, [level, hillside]);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Owner)).Distinct()).IsEquivalentTo(
            [(PathCriteria.PathLevelAcross, Hillside.ToString()), (PathCriteria.PathWalkedAlong, Level.ToString())]);
    }
}
