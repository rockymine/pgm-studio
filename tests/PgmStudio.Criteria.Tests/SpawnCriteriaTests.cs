using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class SpawnCriteriaTests
{
    private static readonly StampId Walled = new(ThingKinds.Spawn, "walled", 0);
    private static readonly StampId Open = new(ThingKinds.Spawn, "open", 0);

    [Test]
    public async Task A_spawn_sealed_in_its_room_does_not_walk_out_and_one_with_a_cube_in_its_point_is_not_clear()
    {
        var record = new WorldProvenance();
        record.ClaimRect(0, 0, 30, 4, 0, 9);
        record.Claim(22, 2, 10, 10, new StampId(ThingKinds.IronCube, "cube", 0));
        var places = new HashSet<WalkPlace>();
        for (var x = 0; x <= 4; x++)
            for (var z = 0; z <= 4; z++) places.Add(new WalkPlace(x, z, 10));
        for (var x = 20; x <= 30; x++)
            for (var z = 0; z <= 4; z++) places.Add(new WalkPlace(x, z, 10));
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), new CellRect(0, 0, 31, 5),
            Clear: places.ToDictionary(place => place, _ => 3));
        var intent = new MapIntent
        {
            Spawns =
            [
                new SpawnIntent { Team = "red", Stamp = Walled, Point = new Pt(2.5, 10, 2.5), Protection = [new PgmRectangle(0, 0, 5, 5)] },
                new SpawnIntent { Team = "blue", Stamp = Open, Point = new Pt(22.5, 10, 2.5), Protection = [new PgmRectangle(20, 0, 25, 5)] },
            ],
        };

        var faults = SpawnCriteria.Judge(record, intent, ground);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Owner))).IsEquivalentTo(
            [(SpawnCriteria.SpawnWalksOut, Walled.ToString()), (SpawnCriteria.SpawnPointClear, Open.ToString())]);
    }
}
