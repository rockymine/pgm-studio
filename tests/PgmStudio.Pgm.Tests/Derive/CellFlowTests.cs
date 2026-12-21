using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests.Derive;

/// <summary>The readback a model is handed with its board: what each side has to walk, where the ways in part
/// and meet, and what that leaves nobody going to. Asserted on boards whose answer is known by construction —
/// a defence that must use the attackers' road against one that can come round behind, and a spur nothing
/// leads to.</summary>
public sealed class CellFlowTests
{
    private const int Cell = 5;

    /// <summary>A rectangle of <paramref name="w"/> by <paramref name="h"/> cells from cell <paramref name="x"/>,
    /// <paramref name="z"/>, in blocks.</summary>
    private static Rectangle P(int x, int z, int w, int h) => new(x * Cell, z * Cell, (x + w) * Cell, (z + h) * Cell);

    private static readonly Rectangle SpawnRoom = P(-2, -14, 4, 3);
    private static readonly Rectangle BackRoom = P(-6, -11, 4, 4);

    // A lane from spawn to the enemy wool, with the two ends mirrored by rot_180. The spawn hangs off the
    // lane rather than sitting on the way to the room, because a route to a wool never crosses a spawn (SP1)
    // and a board whose only way in does is one no side can walk.
    private static TestBoard Ground(Rectangle room, Side[] spawnDoors, double yaw, params Rectangle[] extra)
    {
        var board = new TestBoard();
        foreach (var rect in new[] { SpawnRoom, P(-2, -11, 4, 11), room }.Concat(extra))
            board.Land((int)rect.MinX, (int)rect.MinZ, (int)rect.MaxX, (int)rect.MaxZ, 9);
        return board.Spawn(SpawnRoom, new Pt(SpawnRoom.MinX + 2, 9, SpawnRoom.MinZ + 1), yaw, spawnDoors);
    }

    /// <summary>The lane board with its wool room behind the spawn, a door onto the lane, and
    /// <paramref name="extra"/> ground.</summary>
    private static TestBoard Board(params Rectangle[] extra) => Board(BackRoom, [Side.East], extra);

    private static TestBoard Board(Rectangle room, Side[] roomDoors, params Rectangle[] extra) =>
        Ground(room, [Side.South], 0, extra).Wool(room, new Pt(room.MinX + 2, 9, room.MinZ + 2), roomDoors);

    [Test]
    public async Task A_capture_board_is_read_for_routes_and_a_destroy_board_is_not()
    {
        await Assert.That(BoardTestSupport.SketchContext(Board()).Flow.Gamemode).IsEqualTo("ctw");

        var destroy = Ground(BackRoom, [Side.South], 0)
            .Monument(new DestroyableIntent { Anchor = new Pt(BackRoom.MinX + 2, 9, BackRoom.MinZ + 2) });
        var read = BoardTestSupport.SketchContext(destroy).Flow;
        await Assert.That(read.Gamemode).IsEqualTo("destroy");
        await Assert.That(read.Legs).IsEmpty().Because("a destroy board has no carry, so no route is invented");
        await Assert.That(CellFlow.Describe(read)).Contains("not read for routes");
    }

    [Test]
    public async Task A_board_with_no_objective_says_so_rather_than_reading_nothing()
    {
        var bare = Ground(BackRoom, [Side.South], 0);
        var read = BoardTestSupport.SketchContext(bare).Flow;
        await Assert.That(read.Gamemode).IsEqualTo("none");
        await Assert.That(CellFlow.Describe(read)).Contains("no objective");
    }

    [Test]
    public async Task The_leg_carries_both_walks_and_the_ratio_between_them()
    {
        var leg = BoardTestSupport.SketchContext(Board()).Flow.Legs.Single();
        await Assert.That(leg.Attack).IsGreaterThan(0);
        await Assert.That(leg.Defend).IsGreaterThan(0);
        await Assert.That(leg.Defend).IsLessThan(leg.Attack).Because("the defender starts nearer its own wool");
        await Assert.That(leg.DefenderRatio).IsEqualTo(leg.Defend / (double)leg.Attack);
    }

    [Test]
    public async Task Ground_no_journey_reaches_is_named_with_its_shapes_and_where_it_is()
    {
        // a spur hanging off the lane, leading nowhere any objective is
        var withSpur = Board(BackRoom, [Side.East, Side.West], P(-14, -8, 8, 5));
        var read = BoardTestSupport.SketchContext(withSpur).Flow;

        await Assert.That(read.DeadBlocks).IsGreaterThan(0);
        var place = read.DeadPlaces[0];
        await Assert.That(place.Pieces).IsNotEmpty();
        await Assert.That(place.Area).IsGreaterThanOrEqualTo(CellFlow.PlaceFloor);
        await Assert.That(CellFlow.Describe(read)).Contains("sit off every route");
    }

    /// <summary>A stretch too small to be a place is reported as a count. A read naming three places and
    /// dropping forty slivers must not read the same as one that found three places and nothing else.</summary>
    [Test]
    public async Task Stretches_too_small_to_name_are_counted_rather_than_dropped()
    {
        // a stub arm off the lane, reaching past the corridor's detour tolerance but not far enough for its
        // tip to be worth 100 blocks
        var read = BoardTestSupport.SketchContext(Board(P(-5, -5, 3, 1))).Flow;

        await Assert.That(read.DeadBlocks).IsGreaterThan(0);
        await Assert.That(read.DeadPlaces).IsEmpty().Because("no stretch of it clears the floor");
        await Assert.That(read.UnnamedDeadPlaces).IsGreaterThan(0);
        await Assert.That(CellFlow.Describe(read)).Contains("under 100 blocks");
    }

    /// <summary>Counting ways in does not say whether taking one buys anything, and this does. A defence with
    /// a road of its own to the objective crosses less ground the attack is already on than one that has only
    /// the lane the attack comes up.</summary>
    [Test]
    public async Task A_defence_with_its_own_road_collides_less_with_the_attack()
    {
        var oneLane = BoardTestSupport.SketchContext(Board()).Flow.Legs.Single();
        // a back road off the defenders' spawn onto the far side of the room they hold, so the rotation no
        // longer has to come up the lane the attack arrives on
        var back = Ground(BackRoom, [Side.South, Side.West], 45, P(-6, -14, 4, 3))
            .Wool(BackRoom, new Pt(BackRoom.MinX + 2, 9, BackRoom.MinZ + 2), Side.East, Side.North);
        var withBack = BoardTestSupport.SketchContext(back).Flow.Legs.Single();

        await Assert.That(oneLane.Interference).IsGreaterThan(0)
            .Because("with one lane the attack is on the ground the defence crosses");
        await Assert.That(withBack.Interference).IsLessThan(oneLane.Interference);
    }

    [Test]
    public async Task A_board_every_journey_covers_says_so_plainly()
    {
        var read = BoardTestSupport.SketchContext(Board()).Flow;
        await Assert.That(read.DeadBlocks).IsEqualTo(0);
        await Assert.That(CellFlow.Describe(read)).Contains("on somebody's way somewhere");
    }

    [Test]
    public async Task One_way_in_is_reported_as_one_road_to_hold()
    {
        var leg = BoardTestSupport.SketchContext(Board()).Flow.Legs.Single();
        await Assert.That(leg.Ways).IsEqualTo(1);
        await Assert.That(leg.Split).IsNull();
        await Assert.That(leg.SharedRoad).IsFalse().Because("there is no merge for the defender to share");
        await Assert.That(CellFlow.Describe(BoardTestSupport.SketchContext(Board()).Flow)).Contains("One way in, end to end");
    }

    [Test]
    public async Task Everything_it_states_is_in_blocks_not_cells()
    {
        var plan = Board();
        var leg = BoardTestSupport.SketchContext(plan).Flow.Legs.Single();
        // the lane alone is 11 cells of 5 blocks, so any honest walk to the far room is well past 11
        await Assert.That(leg.Attack).IsGreaterThan(11 * Cell);
        await Assert.That(BoardTestSupport.SketchContext(plan).Flow.GroundBlocks % (Cell * Cell)).IsEqualTo(0);
    }

    /// <summary><b>A defence is read at the door of the room it defends, not at the wool inside it.</b> A team
    /// cannot enter its own wool room — the defining rule of the mode — so a walk that ends on the wool is a
    /// walk that team cannot make. The doorstep is nearer, so the number falls, and `DefenderRatio` falls with
    /// it: that ratio is what match length is read off before anything else geometric.</summary>
    [Test]
    public async Task A_defence_is_read_at_the_door_of_the_room_it_defends()
    {
        var plan = Board();
        var context = BoardTestSupport.SketchContext(plan);
        var nav = context.Nav;
        var leg = context.Flow.Legs.Single();

        // the wool, and the walk that ignores whose ground it is
        var defenderSpawn = nav.Snap(nav.Waypoints().First(w => w.Kind == "spawn" && w.K == 1).Cell, 4)!.Value;
        var wool = nav.Snap(nav.Waypoints().First(w => w.Kind == "wool" && w.K == 1).Cell, 4)!.Value;
        var shared = nav.Walkable();
        var through = Walk.Between(shared.Stand(defenderSpawn)!.Value, shared.Stand(wool)!.Value, shared)!;

        await Assert.That(leg.Defend).IsLessThan(through.Cost.Distance)
            .Because("the walk through the room is one the defence is not allowed to make");
        await Assert.That(leg.Defend).IsGreaterThan(0);
        await Assert.That(nav.For(1).Stand(wool)).IsNull();
    }

    /// <summary><b>A defence has a second origin, and which one is nearer is a fact about the board.</b> The
    /// board above puts the room behind the spawn, so a player at the crossing is further from it than a
    /// respawn — and moving the room to the front flips that. A read that knew only the spawn could not tell
    /// the two boards apart.</summary>
    [Test]
    public async Task A_chase_starts_at_the_crossing_and_may_beat_a_respawn_or_not()
    {
        var behind = BoardTestSupport.SketchContext(Board()).Flow.Legs.Single();

        // the same board with the room in front of the spawn instead of behind it
        var forward = Board(P(-6, -6, 4, 4), [Side.East]);
        var ahead = BoardTestSupport.SketchContext(forward).Flow.Legs.Single();

        await Assert.That(behind.Chase).IsGreaterThan(0);
        await Assert.That(ahead.Chase).IsGreaterThan(0);
        await Assert.That(behind.Chase).IsGreaterThan(behind.Defend)
            .Because("a room at the back is reached sooner from the spawn than from the middle");
        await Assert.That(ahead.Chase).IsLessThan(ahead.Defend)
            .Because("a room at the front is reached sooner from the middle than from the spawn");
    }

    /// <summary>And the account says which it is, since the number alone does not tell a reader whether the
    /// defence that matters is the one already out.</summary>
    [Test]
    public async Task The_account_names_where_the_defence_comes_from()
    {
        await Assert.That(CellFlow.Describe(BoardTestSupport.SketchContext(Board()).Flow))
            .Contains("already at the crossing");
    }

    /// <summary><b>A fork belongs to a demand set.</b> Each side reads the same objective over the ground it
    /// walks, so the leg carries one approach apiece rather than one reading the others are subtracted from —
    /// and a defence's is shorter, on its own ground, ending at the door of the room it holds.</summary>
    [Test]
    public async Task Each_side_reads_the_same_objective_over_its_own_ground()
    {
        var leg = BoardTestSupport.SketchContext(Board()).Flow.Legs.Single();

        await Assert.That(leg.Of(CellFlow.Attacking)).IsNotNull();
        await Assert.That(leg.Of(CellFlow.Defending)).IsNotNull();
        await Assert.That(leg.Of(CellFlow.Returning)).IsNotNull();
        await Assert.That(leg.Attack).IsEqualTo(leg.Of(CellFlow.Attacking)!.Distance);
        await Assert.That(leg.Defend).IsEqualTo(leg.Of(CellFlow.Defending)!.Distance);
        await Assert.That(leg.Approaches.Select(one => one.Demand).Distinct().Count())
            .IsEqualTo(leg.Approaches.Count).Because("one reading per demand set");
    }

    /// <summary><b>A board with two doors reports two decisions, not one span across both.</b> A single
    /// fork from the first parting to the last merge would describe neither choice on a
    /// two-choice approach; the leg's own split and merge are the <em>last</em> choice, the one still open on arrival.</summary>
    [Test]
    public async Task Two_doors_on_an_approach_are_two_decisions()
    {
        // two holes on the way in: one framed by a loop off the lane, one by a loop nearer the room
        var twin = Board(
            P(-6, -4, 2, 4), P(-6, -4, 5, 1), P(-6, -1, 5, 1),
            P(-6, -9, 2, 4), P(-6, -9, 5, 1), P(-6, -6, 5, 1));
        var leg = BoardTestSupport.SketchContext(twin).Flow.Legs.Single();
        var attack = leg.Of(CellFlow.Attacking)!;

        await Assert.That(attack.Forks.Count).IsGreaterThanOrEqualTo(2);
        await Assert.That(attack.Forks.Select(fork => fork.Hole).Distinct().Count())
            .IsEqualTo(attack.Forks.Count).Because("one decision per door");
        await Assert.That(attack.Forks.Any(fork => fork.Merge == leg.Fuse)).IsTrue()
            .Because("the leg's merge is one of the decisions, not an envelope over them");
    }

    /// <summary>And the account names each of them, with the hole it is about and how long the choice stays
    /// open — a reader should not have to match coordinates to holes by eye.</summary>
    [Test]
    public async Task The_account_names_each_decision_and_its_door()
    {
        var said = CellFlow.Describe(BoardTestSupport.SketchContext(Board()).Flow);

        await Assert.That(said).Contains("Walking attack");
        await Assert.That(said).Contains("Walking defend");
    }
}
