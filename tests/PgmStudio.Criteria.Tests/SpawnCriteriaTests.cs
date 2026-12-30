using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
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
                new SpawnIntent { Team = "red", Stamp = Walled, X = 2.5, Z = 2.5, Height = new Height.Absolute(10) },
                new SpawnIntent { Team = "blue", Stamp = Open, X = 22.5, Z = 2.5, Height = new Height.Absolute(10), Turn = -90 },
            ],
        };

        var faults = Failing.Of(new Space(record, Ground: ground, Standing: Standing.Stated(intent)), SpawnCriteria.All);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject.ToString()))).IsEquivalentTo(
            [(SpawnCriteria.SpawnWalksOut, Walled.For(PieceKinds.House).ToString()), (SpawnCriteria.SpawnPointClear, Open.For(PieceKinds.House).ToString())]);
    }

    [Test]
    [Arguments(2.0, true)]
    [Arguments(2.5, false)]
    public async Task A_point_on_a_grid_line_is_not_clear_where_a_block_stands_on_any_block_it_covers(double x, bool fails)
    {
        var spawn = new PieceId(PieceKinds.Spawn, "grid", 0);
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 4, 0, 9, spawn);
        record.Lay(1, 2, 10, 10, new PieceId(PieceKinds.IronCube, "cube", 0));
        var intent = new MapIntent { Spawns = [new SpawnIntent { Team = "red", Stamp = spawn, X = x, Z = 2.5, Height = new Height.Absolute(10) }] };

        var faults = Failing.Of(new Space(record, Standing: Standing.Stated(intent)), [SpawnCriteria.SpawnPointClear]);

        await Assert.That(faults.Any()).IsEqualTo(fails);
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
                new SpawnIntent { Team = "red", Stamp = facing, X = 2.5, Z = 2.5, Height = new Height.Absolute(10), Turn = -90 },
                new SpawnIntent { Team = "blue", Stamp = away, X = 37.5, Z = 2.5, Height = new Height.Absolute(10), Turn = -90 },
            ],
        };

        var faults = Failing.Of(new Space(record, Ground: ground, Standing: Standing.Stated(intent)), SpawnCriteria.All);

        await Assert.That(faults.Where(fault => fault.Criterion == SpawnCriteria.SpawnFacesWayOut).Select(fault => fault.Subject.ToString()))
            .IsEquivalentTo([away.For(PieceKinds.House).ToString()]);
    }

    [Test]
    [Arguments(7, 20, false, 7)]
    [Arguments(8, 20, false, null)]
    [Arguments(20, 3, false, null)]
    [Arguments(20, 3, true, null)]
    public async Task Void_ahead_of_a_spawn_door_is_named_and_void_beside_it_or_under_the_eaves_is_not(int ahead, int beside, bool eaves, int? named)
    {
        var spawn = new PieceId(PieceKinds.Spawn, "spawn", 0);
        var record = new WorldProvenance();
        var world = new VoxelWorld();
        record.LayRect(0, -beside, 4 + ahead, 4 + beside, 0, 9);
        for (var x = 0; x <= 4 + ahead; x++)
            for (var z = -beside; z <= 4 + beside; z++) world.SetBlock(x, 0, z, Blocks.Bedrock);
        record.LayRect(0, 0, 4, 4, 9, 9, spawn);
        record.LayRect(4, 2, 4, 2, 13, 13, spawn, "house/wall");
        record.LayRect(0, 0, 4, 0, 10, 12, spawn, "house/wall");
        record.LayRect(0, 4, 4, 4, 10, 12, spawn, "house/wall");
        record.LayRect(0, 1, 0, 3, 10, 12, spawn, "house/wall");
        record.LayRect(4, 1, 4, 1, 10, 12, spawn, "house/wall");
        record.LayRect(4, 3, 4, 3, 10, 12, spawn, "house/wall");
        record.Clear([(4, 2)], 10, 12, spawn, StampParts.HouseDoor);
        if (eaves)
        {
            record.LayRect(-1, 0, -1, 4, 9, 9, spawn, StampParts.HouseFoundation);
            record.LayRect(-1, 0, -1, 4, 13, 13, spawn, "house/roof");
            record.LayRect(-1, 4, -1, 4, 12, 12, spawn, "house/postAndBeam");
        }
        var places = Enumerable.Range(-1, 6 + ahead).SelectMany(x => Enumerable.Range(-beside, 5 + 2 * beside).Select(z => new WalkPlace(x, z, 10))).ToHashSet();
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(-1, -beside, 6 + ahead, 5 + 2 * beside),
            Clear: places.ToDictionary(place => place, _ => 3));
        var intent = new MapIntent { Spawns = [new SpawnIntent { Team = "red", Stamp = spawn, X = 2.5, Z = 2.5, Height = new Height.Absolute(10), Turn = -90 }] };

        var faults = Failing.Of(new Space(record, world, ground, Standing: Standing.Stated(intent)), SpawnCriteria.SpawnDoorOffVoid);

        await Assert.That(faults.Select(fault => (int?)fault.Measured).SingleOrDefault()).IsEqualTo(named);
    }
}
