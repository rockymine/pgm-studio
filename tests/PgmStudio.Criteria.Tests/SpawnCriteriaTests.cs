using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class SpawnCriteriaTests
{
    private static readonly PieceId Walled = new(PieceKinds.Spawn, "walled", 0);
    private static readonly PieceId Open = new(PieceKinds.Spawn, "open", 0);

    [Test]
    public async Task A_spawn_sealed_in_its_room_does_not_walk_out_and_one_with_a_cube_in_its_point_is_not_clear()
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, 30, 4, 0, 9);
        record.LayRect(0, 0, 4, 4, 9, 9, Walled);
        record.LayRect(20, 0, 24, 4, 9, 9, Open);
        record.Lay(22, 2, 10, 10, new PieceId(PieceKinds.IronCube, "cube", 0));
        var places = new HashSet<WalkPlace>();
        for (var x = 0; x <= 4; x++)
            for (var z = 0; z <= 4; z++) places.Add(new WalkPlace(x, z, 10));
        for (var x = 20; x <= 30; x++)
            for (var z = 0; z <= 4; z++) places.Add(new WalkPlace(x, z, 10));
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(0, 0, 31, 5),
            Clear: places.ToDictionary(place => place, _ => 3));
        var intent = new MapIntent
        {
            Spawns =
            [
                new SpawnIntent { Team = "red", Stamp = Walled, Point = new Pt(2.5, 10, 2.5) },
                new SpawnIntent { Team = "blue", Stamp = Open, Point = new Pt(22.5, 10, 2.5), Yaw = -90 },
            ],
        };

        var faults = CriteriaCatalogue.Judge(new Space(record, Ground: ground, Standing: Standing.Stated(intent)), SpawnCriteria.All);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject.ToString()))).IsEquivalentTo(
            [(SpawnCriteria.SpawnWalksOut, Walled.ToString()), (SpawnCriteria.SpawnPointClear, Open.ToString())]);
    }

    [Test]
    public async Task A_spawn_facing_its_way_out_passes_and_one_facing_its_back_wall_fails()
    {
        var facing = new PieceId(PieceKinds.Spawn, "facing", 0);
        var away = new PieceId(PieceKinds.Spawn, "away", 0);
        var record = new WorldProvenance();
        record.LayRect(0, 0, 40, 4, 0, 9);
        record.LayRect(0, 0, 4, 4, 9, 9, facing);
        record.LayRect(35, 0, 40, 4, 9, 9, away);
        var places = new HashSet<WalkPlace>(Enumerable.Range(0, 41).SelectMany(x => Enumerable.Range(0, 5).Select(z => new WalkPlace(x, z, 10))));
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(0, 0, 41, 5),
            Clear: places.ToDictionary(place => place, _ => 3));
        var intent = new MapIntent
        {
            Spawns =
            [
                new SpawnIntent { Team = "red", Stamp = facing, Point = new Pt(2.5, 10, 2.5), Yaw = -90 },
                new SpawnIntent { Team = "blue", Stamp = away, Point = new Pt(37.5, 10, 2.5), Yaw = -90 },
            ],
        };

        var faults = CriteriaCatalogue.Judge(new Space(record, Ground: ground, Standing: Standing.Stated(intent)), SpawnCriteria.All);

        await Assert.That(faults.Where(fault => fault.Criterion == SpawnCriteria.SpawnFacesWayOut).Select(fault => fault.Subject.ToString()))
            .IsEquivalentTo([away.ToString()]);
    }
}
