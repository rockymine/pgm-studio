using PgmStudio.Build.Reading;
using PgmStudio.Geom;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>Where a lane to a wool room begins, on drawn land with a hub of 50 by 50 blocks and the front at its north edge.</summary>
public sealed class WoolLaneTests
{
    private static readonly Columns Hub = Rect(0, 0, 50, 50), Front = Rect(0, 0, 50, 1), Spawn = Rect(5, 40, 1, 1);

    private static Columns Rect(int minX, int minZ, int width, int depth) => Columns.Of(ColumnRect.FromSize(minX, minZ, width, depth));

    private static Columns All(params Columns[] parts) => parts.Aggregate(Columns.Empty, (land, part) => land.Union(part));

    [Test]
    public async Task A_lane_goes_round_a_corner_and_begins_where_it_leaves_the_hub()
    {
        var (leg, foot, room) = (Rect(50, 20, 30, 10), Rect(80, 20, 10, 30), Rect(80, 50, 10, 10));
        var lane = WoolLane.Of(All(Hub, leg, foot, room), room, Front, Spawn).Single();
        await Assert.That(lane.Except(All(leg, foot))).IsEmpty();
        await Assert.That(All(leg, foot).Except(lane).Count).IsLessThanOrEqualTo(10);
    }

    [Test]
    public async Task A_lane_begins_at_the_first_narrow_place_and_keeps_the_ground_that_widens_round_a_hole_after_it()
    {
        var hole = Rect(75, 20, 10, 10);
        var (neck, ring, tail, room) = (Rect(50, 20, 20, 10), Rect(65, 10, 30, 30).Except(hole), Rect(95, 20, 20, 10), Rect(115, 20, 10, 10));
        var lane = WoolLane.Of(All(Hub, neck, ring, tail, room), room, Front, Spawn).Single();
        await Assert.That(lane.Overlaps(Hub)).IsFalse();
        await Assert.That(ring.Except(lane)).IsEmpty();
        await Assert.That(lane.Overlaps(hole)).IsFalse();
    }

    [Test]
    public async Task A_lane_begins_behind_the_last_spawn_or_other_wool_on_the_way()
    {
        var (leg, room) = (Rect(50, 20, 60, 10), Rect(110, 20, 10, 10));
        var land = All(Hub, leg, room);
        var spawn = Rect(80, 22, 1, 1);
        var behind = WoolLane.Of(land, room, Front, spawn).Single();
        await Assert.That(behind.Overlaps(spawn)).IsFalse();
        await Assert.That(behind.Bounds.MinX).IsBetween(76, 84);
        await Assert.That(WoolLane.Of(land, room, Front, Spawn).Single().Bounds.MinX).IsLessThanOrEqualTo(51);
    }

    [Test]
    public async Task Ground_far_wider_than_the_lane_behind_it_is_no_part_of_the_lane()
    {
        // a hub only 30 blocks deep, which one cut of 30 closes already
        var (hub, leg, room) = (Rect(0, 0, 60, 30), Rect(60, 10, 40, 10), Rect(100, 10, 10, 10));
        var lane = WoolLane.Of(All(hub, leg, room), room, Rect(0, 0, 1, 30), Rect(2, 2, 1, 1)).Single();
        await Assert.That(lane.Bounds.MinX).IsBetween(58, 61);
    }

    [Test]
    public async Task A_room_in_a_clamp_has_two_lanes()
    {
        var room = Rect(80, 10, 10, 30);
        var (north, south) = (Rect(50, 0, 40, 10), Rect(50, 40, 40, 10));
        var lanes = WoolLane.Of(All(Hub, north, south, room), room, Front, Spawn);
        await Assert.That(lanes.Count).IsEqualTo(2);
        await Assert.That(lanes[0].Overlaps(lanes[1])).IsFalse();
        await Assert.That(lanes.Count(lane => lane.Overlaps(north) && !lane.Overlaps(south))).IsEqualTo(1);
    }

    [Test]
    public async Task A_room_at_the_corner_of_a_block_has_no_lane_and_an_island_of_its_own_is_all_lane()
    {
        var corner = Rect(40, 40, 10, 10);
        await Assert.That(WoolLane.Of(Hub, corner, Front, Spawn)).IsEmpty();

        var island = Rect(100, 0, 40, 20);
        var room = Rect(130, 5, 10, 10);
        await Assert.That(WoolLane.Of(island, room, Rect(100, 0, 1, 20), Spawn).Single()).IsEqualTo(island.Except(room));
    }

    [Test]
    public async Task A_board_read_in_cells_answers_the_lane_the_blocks_do()
    {
        // the same land at five blocks a cell
        var room = Rect(22, 4, 2, 2);
        var lane = WoolLane.Of(All(Rect(0, 0, 10, 10), Rect(10, 4, 12, 2), room), room, Rect(0, 0, 10, 1), Rect(1, 8, 1, 1), 5).Single();
        await Assert.That(lane.Bounds.MinX).IsBetween(10, 11);
        await Assert.That(lane.Bounds.MaxX).IsEqualTo(22);
    }

    [Test]
    public async Task A_lane_ends_straight_where_it_meets_the_hub()
    {
        // the hub's edge runs back two blocks beside the lane, so a slanted cut fits just inside it
        var hub = All(Rect(0, 0, 50, 50), Rect(48, 30, 4, 20)).Except(Rect(48, 0, 2, 20));
        var (leg, room) = (Rect(48, 20, 32, 10), Rect(80, 20, 10, 10));
        var lane = WoolLane.Of(All(hub, leg, room), room, Front, Spawn).Single();
        await Assert.That(lane).IsEqualTo(Rect(lane.Bounds.MinX, 20, 80 - lane.Bounds.MinX, 10));
        await Assert.That(lane.Bounds.MinX).IsBetween(48, 52);
    }

    [Test]
    public async Task A_room_in_ground_of_its_own_behind_a_neck_keeps_only_that_ground_and_not_the_hole_before_it()
    {
        var hole = Rect(56, 18, 10, 8);
        var (ring, neck, pocket, room) = (Rect(50, 4, 26, 36).Except(hole), Rect(76, 16, 2, 12), Rect(78, 8, 26, 28), Rect(84, 17, 10, 10));
        var lane = WoolLane.Of(All(Hub, ring, neck, pocket, room), room, Front, Spawn).Single();
        await Assert.That(lane.Overlaps(ring)).IsFalse();
        await Assert.That(pocket.Except(room).Except(lane)).IsEmpty();
    }
}
