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

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject)).Distinct()).IsEquivalentTo(
            [(PathCriteria.PathLevelAcross, Hillside.ToString()), (PathCriteria.PathWalkedAlong, Level.ToString())]);
    }

    [Test]
    public async Task A_path_stopping_in_a_spawn_door_passes_and_one_running_through_the_room_fails()
    {
        var atDoor = new StampId(ThingKinds.Stroke, "door", 0);
        var through = new StampId(ThingKinds.Stroke, "through", 0);
        var record = new WorldProvenance();
        record.ClaimRect(0, 0, 29, 29, 0, 9);
        record.ClaimRect(10, 10, 19, 19, 10, 14, new StampId(ThingKinds.Spawn, "red", 0));
        var door = new StrokeRoute(atDoor, true, [.. Enumerable.Range(0, 12).Select(x => (x, 12))]);
        var room = new StrokeRoute(through, true, [.. Enumerable.Range(0, 18).Select(x => (x, 16))]);

        var faults = PathCriteria.Judge(record, [door, room]);

        await Assert.That(faults.Where(fault => fault.Criterion == PathCriteria.PathOutsideSpawn).Select(fault => fault.Subject))
            .IsEquivalentTo([through.ToString()]);
    }
}
