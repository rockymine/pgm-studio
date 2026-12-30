using PgmStudio.Measures;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class WoolRoomCriteriaTests
{
    private static readonly PieceId Corner = new(PieceKinds.WoolRoom, "corner", 0);
    private static readonly PieceId Inland = new(PieceKinds.WoolRoom, "inland", 0);

    [Test]
    public async Task A_room_inland_is_not_in_a_corner_and_one_with_a_strip_before_the_void_is_walked_round()
    {
        var record = new WorldProvenance();
        record.LayRect(-1, -1, 30, 10, 0, 9);
        record.LayRect(0, 0, 4, 4, 10, 13, Corner);
        record.LayRect(14, 2, 18, 6, 10, 13, Inland);
        var strip = Enumerable.Range(0, 5).Select(z => new WalkPlace(-1, z, 10)).ToHashSet();
        var intent = new MapIntent { Spawns = [new SpawnIntent { Team = "red", X = -0.5, Z = 2.5, Height = new Height.Absolute(10) }] };

        var faults = Failing.Of(new Space(record, new VoxelWorld(), new WalkGround(strip, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-1, -1, 32, 12)), Standing: Standing.Stated(intent)), WoolRoomCriteria.All);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject.ToString()))).IsEquivalentTo(
            [(WoolRoomCriteria.WoolRoomNotWalkedRound, Corner.For(PieceKinds.House).ToString()), (WoolRoomCriteria.WoolRoomInCorner, Inland.For(PieceKinds.House).ToString())]);
    }

    [Test]
    public async Task A_door_over_the_void_fails_and_a_door_onto_ground_one_step_down_passes()
    {
        var onGround = new PieceId(PieceKinds.WoolRoom, "ground", 0);
        var onVoid = new PieceId(PieceKinds.WoolRoom, "void", 0);
        var record = new WorldProvenance();
        record.LayRect(0, -3, 4, -1, 0, 9);
        var places = new HashSet<WalkPlace>(Enumerable.Range(0, 5).SelectMany(x => Enumerable.Range(-3, 3).Select(z => new WalkPlace(x, z, 10))));
        foreach (var (room, x0) in new[] { (onGround, 0), (onVoid, 10) })
        {
            record.LayRect(x0, 0, x0 + 4, 4, 10, 10, room);
            record.LayRect(x0, 0, x0 + 1, 0, 11, 14, room, "house/wall");
            record.LayRect(x0 + 3, 0, x0 + 4, 0, 11, 14, room, "house/wall");
            record.Lay([(x0 + 2, 0)], 13, 14, room, "house/wall");
            record.Clear([(x0 + 2, 0)], 11, 12, room, StampParts.HouseDoor);
            record.LayRect(x0, 4, x0 + 4, 4, 11, 14, room, "house/wall");
            record.LayRect(x0, 1, x0, 3, 11, 14, room, "house/wall");
            record.LayRect(x0 + 4, 1, x0 + 4, 3, 11, 14, room, "house/wall");
            record.LayRect(x0, 0, x0 + 4, 4, 15, 15, room);
            places.UnionWith(Enumerable.Range(x0 + 1, 3).SelectMany(x => Enumerable.Range(1, 3).Select(z => new WalkPlace(x, z, 11))));
            places.Add(new WalkPlace(x0 + 2, 0, 11));
        }

        var faults = Failing.Of(new Space(record, new VoxelWorld(), new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-1, -4, 20, 10))), WoolRoomCriteria.All);

        await Assert.That(faults.Where(fault => fault.Criterion == WoolRoomCriteria.WoolDoorMeetsGround).Select(fault => fault.Subject.ToString()))
            .IsEquivalentTo([onVoid.For(PieceKinds.House).ToString()]);
    }

    [Test]
    public async Task A_door_with_a_redstone_line_before_it_is_marked_and_one_without_is_not()
    {
        var onGround = new PieceId(PieceKinds.WoolRoom, "ground", 0);
        var onVoid = new PieceId(PieceKinds.WoolRoom, "void", 0);
        var record = new WorldProvenance();
        record.LayRect(0, -3, 4, -1, 0, 9);
        var places = new HashSet<WalkPlace>(Enumerable.Range(0, 5).SelectMany(x => Enumerable.Range(-3, 3).Select(z => new WalkPlace(x, z, 10))));
        foreach (var (room, x0) in new[] { (onGround, 0), (onVoid, 10) })
        {
            record.LayRect(x0, 0, x0 + 4, 4, 10, 10, room);
            record.LayRect(x0, 0, x0 + 1, 0, 11, 14, room, "house/wall");
            record.LayRect(x0 + 3, 0, x0 + 4, 0, 11, 14, room, "house/wall");
            record.Lay([(x0 + 2, 0)], 13, 14, room, "house/wall");
            record.Clear([(x0 + 2, 0)], 11, 12, room, StampParts.HouseDoor);
            record.LayRect(x0, 4, x0 + 4, 4, 11, 14, room, "house/wall");
            record.LayRect(x0, 1, x0, 3, 11, 14, room, "house/wall");
            record.LayRect(x0 + 4, 1, x0 + 4, 3, 11, 14, room, "house/wall");
            record.LayRect(x0, 0, x0 + 4, 4, 15, 15, room);
            places.UnionWith(Enumerable.Range(x0 + 1, 3).SelectMany(x => Enumerable.Range(1, 3).Select(z => new WalkPlace(x, z, 11))));
            places.Add(new WalkPlace(x0 + 2, 0, 11));
        }

        record.Lay([(1, -1), (2, -1), (3, -1)], 10, 10, onGround, StampParts.Line);
        var faults = Failing.Of(new Space(record, new VoxelWorld(), new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-1, -4, 20, 10))), WoolRoomCriteria.All);

        await Assert.That(faults.Where(fault => fault.Criterion == WoolRoomCriteria.WoolDoorMarked).Select(fault => fault.Subject.ToString()))
            .IsEquivalentTo([onVoid.For(PieceKinds.House).ToString()]);
    }

    [Test]
    public async Task Each_door_with_less_than_a_free_block_and_the_row_of_the_line_before_it_is_named_with_the_fix()
    {
        var record = new WorldProvenance();
        var edge = new List<ColumnRect>();
        Room("onEdge", 0, 0, null);
        Room("tight", 20, 1, null);
        Room("roomy", 40, 2, null);
        Room("twoDoors", 60, 1, 1);
        Room("onVoid", 80, null, null);
        var space = new Space(record, new VoxelWorld(), Regions: new Dictionary<string, Columns> { [PlayRegions.WoolEdge] = Columns.Of(edge) });

        var faults = Failing.Of(space, [WoolRoomCriteria.WoolZoneRoomForLine]).ToDictionary(fault => fault.Subject.Piece!.Value.Unit);

        await Assert.That(faults.Keys).IsEquivalentTo([Unit("onEdge"), Unit("tight"), Unit("twoDoors")]);
        await Assert.That(faults[Unit("onEdge")].Measured).IsEqualTo(0);
        await Assert.That(faults[Unit("tight")].Where).IsEquivalentTo([new BlockPlace(22, 10, 0)]);
        await Assert.That(faults[Unit("twoDoors")].Where).IsEquivalentTo([new BlockPlace(62, 10, 0), new BlockPlace(62, 10, 4)]);
        await Assert.That(faults[Unit("tight")].Raised().Message).EndsWith(WoolRoomCriteria.WoolZoneRoomForLine.Fix!);

        static string Unit(string wool) => new PieceId(PieceKinds.WoolRoom, wool, 0).For(PieceKinds.House).Unit;

        void Room(string unit, int x, int? north, int? south)
        {
            var room = record.Housed(new PieceId(PieceKinds.WoolRoom, unit, 0));
            record.LayRect(x, 0, x + 4, 4, 10, 10, room);
            foreach (var z in new[] { 0, 4 })
                if (z == 0 || south is not null)
                {
                    record.LayRect(x, z, x + 1, z, 11, 14, room, "house/wall");
                    record.LayRect(x + 3, z, x + 4, z, 11, 14, room, "house/wall");
                    record.Clear([(x + 2, z)], 11, 12, room, StampParts.HouseDoor);
                }
                else record.LayRect(x, z, x + 4, z, 11, 14, room, "house/wall");
            record.LayRect(x, 1, x, 3, 11, 14, room, "house/wall");
            record.LayRect(x + 4, 1, x + 4, 3, 11, 14, room, "house/wall");
            if (north is { } ahead) edge.Add(ColumnRect.FromSize(x, -ahead, 5, 1));
            if (south is { } behind) edge.Add(ColumnRect.FromSize(x, 4 + behind, 5, 1));
        }
    }

    [Test]
    public async Task A_room_beside_a_spawn_room_fails_and_one_a_block_apart_passes()
    {
        var beside = new PieceId(PieceKinds.WoolRoom, "beside", 0);
        var apart = new PieceId(PieceKinds.WoolRoom, "apart", 0);
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 4, 10, 13, new PieceId(PieceKinds.Spawn, "red", 0));
        record.LayRect(5, 0, 9, 4, 10, 13, beside);
        record.LayRect(-6, 0, -2, 4, 10, 13, apart);

        var faults = Failing.Of(new Space(record, new VoxelWorld(), new WalkGround(new HashSet<WalkPlace>(), new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-7, -1, 18, 7))), WoolRoomCriteria.All);

        await Assert.That(faults.Where(fault => fault.Criterion == WoolRoomCriteria.WoolRoomApartFromSpawn).Select(fault => fault.Subject.ToString()))
            .IsEquivalentTo([beside.For(PieceKinds.House).ToString()]);
    }

    [Test]
    public async Task A_room_an_enclosure_roofs_is_asked_nothing_and_the_same_room_in_the_open_is()
    {
        async Task Asked(bool roofed)
        {
            var record = new WorldProvenance();
            record.LayRect(-10, -10, 14, 14, 0, 9);
            record.LayRect(0, 0, 4, 4, 10, 13, Inland);
            if (roofed) record.LayRect(-2, -2, 6, 6, 20, 20, new PieceId(PieceKinds.Enclosure, "hall", 0));

            var judged = CriteriaCatalogue.Judge(new Space(record, new VoxelWorld()), WoolRoomCriteria.WoolRoomInCorner);

            await Assert.That(judged.Count).IsEqualTo(roofed ? 0 : 1);
        }
        await Asked(roofed: true);
        await Asked(roofed: false);
    }
}
