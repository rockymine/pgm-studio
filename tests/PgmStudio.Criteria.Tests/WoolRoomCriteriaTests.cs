using PgmStudio.Minecraft.Anvil;
using PgmStudio.Geom;
using PgmStudio.Build.Stamping;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class WoolRoomCriteriaTests
{
    private static readonly StampId Corner = new(ThingKinds.WoolRoom, "corner", 0);
    private static readonly StampId Inland = new(ThingKinds.WoolRoom, "inland", 0);

    [Test]
    public async Task A_room_inland_is_not_in_a_corner_and_one_with_a_strip_before_the_void_is_walked_round()
    {
        var record = new WorldProvenance();
        record.ClaimRect(-1, -1, 30, 10, 0, 9);
        record.ClaimRect(0, 0, 4, 4, 10, 13, Corner);
        record.ClaimRect(14, 2, 18, 6, 10, 13, Inland);
        var strip = Enumerable.Range(0, 5).Select(z => new WalkPlace(-1, z, 10)).ToHashSet();

        var faults = WoolRoomCriteria.Judge(new VoxelWorld(), record, 0, strip, new WalkGround(strip, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-1, -1, 32, 12)));

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject))).IsEquivalentTo(
            [(WoolRoomCriteria.WoolRoomNotWalkedRound, Corner.ToString()), (WoolRoomCriteria.WoolRoomInCorner, Inland.ToString())]);
    }

    [Test]
    public async Task A_door_over_the_void_fails_and_a_door_onto_ground_one_step_down_passes()
    {
        var onGround = new StampId(ThingKinds.WoolRoom, "ground", 0);
        var onVoid = new StampId(ThingKinds.WoolRoom, "void", 0);
        var record = new WorldProvenance();
        record.ClaimRect(0, -3, 4, -1, 0, 9);
        var places = new HashSet<WalkPlace>(Enumerable.Range(0, 5).SelectMany(x => Enumerable.Range(-3, 3).Select(z => new WalkPlace(x, z, 10))));
        foreach (var (room, x0) in new[] { (onGround, 0), (onVoid, 10) })
        {
            record.ClaimRect(x0, 0, x0 + 4, 4, 10, 10, room);
            record.ClaimRect(x0, 0, x0 + 1, 0, 11, 14, room);
            record.ClaimRect(x0 + 3, 0, x0 + 4, 0, 11, 14, room);
            record.Claim(x0 + 2, 0, 13, 14, room);
            record.ClaimRect(x0, 4, x0 + 4, 4, 11, 14, room);
            record.ClaimRect(x0, 1, x0, 3, 11, 14, room);
            record.ClaimRect(x0 + 4, 1, x0 + 4, 3, 11, 14, room);
            record.ClaimRect(x0, 0, x0 + 4, 4, 15, 15, room);
            places.UnionWith(Enumerable.Range(x0 + 1, 3).SelectMany(x => Enumerable.Range(1, 3).Select(z => new WalkPlace(x, z, 11))));
            places.Add(new WalkPlace(x0 + 2, 0, 11));
        }

        var faults = WoolRoomCriteria.Judge(new VoxelWorld(), record, 0, places, new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-1, -4, 20, 10)));

        await Assert.That(faults.Where(fault => fault.Criterion == WoolRoomCriteria.WoolDoorMeetsGround).Select(fault => fault.Subject))
            .IsEquivalentTo([onVoid.ToString()]);
    }

    [Test]
    public async Task A_door_with_a_redstone_line_before_it_is_marked_and_one_without_is_not()
    {
        var onGround = new StampId(ThingKinds.WoolRoom, "ground", 0);
        var onVoid = new StampId(ThingKinds.WoolRoom, "void", 0);
        var record = new WorldProvenance();
        record.ClaimRect(0, -3, 4, -1, 0, 9);
        var places = new HashSet<WalkPlace>(Enumerable.Range(0, 5).SelectMany(x => Enumerable.Range(-3, 3).Select(z => new WalkPlace(x, z, 10))));
        foreach (var (room, x0) in new[] { (onGround, 0), (onVoid, 10) })
        {
            record.ClaimRect(x0, 0, x0 + 4, 4, 10, 10, room);
            record.ClaimRect(x0, 0, x0 + 1, 0, 11, 14, room);
            record.ClaimRect(x0 + 3, 0, x0 + 4, 0, 11, 14, room);
            record.Claim(x0 + 2, 0, 13, 14, room);
            record.ClaimRect(x0, 4, x0 + 4, 4, 11, 14, room);
            record.ClaimRect(x0, 1, x0, 3, 11, 14, room);
            record.ClaimRect(x0 + 4, 1, x0 + 4, 3, 11, 14, room);
            record.ClaimRect(x0, 0, x0 + 4, 4, 15, 15, room);
            places.UnionWith(Enumerable.Range(x0 + 1, 3).SelectMany(x => Enumerable.Range(1, 3).Select(z => new WalkPlace(x, z, 11))));
            places.Add(new WalkPlace(x0 + 2, 0, 11));
        }

        record.Claim([(1, -1), (2, -1), (3, -1)], new Dictionary<(int X, int Z), CourseSet>
            { [(1, -1)] = CourseSet.Span(10, 10), [(2, -1)] = CourseSet.Span(10, 10), [(3, -1)] = CourseSet.Span(10, 10) },
            onGround, StructureStamper.LinePart);
        var faults = WoolRoomCriteria.Judge(new VoxelWorld(), record, 0, places, new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-1, -4, 20, 10)));

        await Assert.That(faults.Where(fault => fault.Criterion == WoolRoomCriteria.WoolDoorMarked).Select(fault => fault.Subject))
            .IsEquivalentTo([onVoid.ToString()]);
    }

    [Test]
    public async Task A_room_beside_a_spawn_room_fails_and_one_a_block_apart_passes()
    {
        var beside = new StampId(ThingKinds.WoolRoom, "beside", 0);
        var apart = new StampId(ThingKinds.WoolRoom, "apart", 0);
        var record = new WorldProvenance();
        record.ClaimRect(0, 0, 4, 4, 10, 13, new StampId(ThingKinds.Spawn, "red", 0));
        record.ClaimRect(5, 0, 9, 4, 10, 13, beside);
        record.ClaimRect(-6, 0, -2, 4, 10, 13, apart);

        var faults = WoolRoomCriteria.Judge(new VoxelWorld(), record, 0, new HashSet<WalkPlace>(), new WalkGround(new HashSet<WalkPlace>(), new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-7, -1, 18, 7)));

        await Assert.That(faults.Where(fault => fault.Criterion == WoolRoomCriteria.WoolRoomApartFromSpawn).Select(fault => fault.Subject))
            .IsEquivalentTo([beside.ToString()]);
    }
}
