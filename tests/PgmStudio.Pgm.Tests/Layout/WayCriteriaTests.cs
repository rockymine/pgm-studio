using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Pgm.Tests.Layout;

/// <summary>The criteria on the walks between the wools, spawns and crossings of a board.</summary>
public sealed class WayCriteriaTests
{
    private static readonly Rectangle LaneRoom = new(0, 0, 10, 50);

    private static readonly Criterion[] OfWools =
    [
        LayoutCriteria.FarthestWoolFromCrossing, LayoutCriteria.WoolCrossingRatio, LayoutCriteria.WoolSpawnRatio,
        LayoutCriteria.WoolSpawnSpread, LayoutCriteria.WoolFrontBalance,
    ];

    // A straight lane 10 blocks wide and 50 long, on a board with no symmetry.
    private static TestBoard Lane() => new TestBoard("none").Land(0, 0, 10, 50, 9);

    private static Space Context(TestBoard board, int cell = 5) => BoardTestSupport.DrawnSpace(board, cell);

    private static double? Measured(Space board, Criterion criterion) =>
        Judge.Ask(board, criterion with { Limits = [new Limit("test", -2, -1, criterion.Limits[0].Unit)] }).SingleOrDefault()?.Measured;

    [Test]
    public async Task The_wools_of_a_team_are_compared_by_their_walks_to_its_spawn()
    {
        var uneven = Context(Lane().Spawn(LaneRoom, new Pt(5, 9, 2.5), 180, Side.North)
            .Wool(LaneRoom, new Pt(5, 9, 22.5), "red").Wool(LaneRoom, new Pt(5, 9, 47.5), "orange"));
        await Assert.That(Measured(uneven, LayoutCriteria.WoolSpawnSpread)).IsEqualTo(25);
        await Assert.That(Measured(uneven, LayoutCriteria.WoolSpawnRatio)!.Value).IsEqualTo(2.25).Within(1e-9);
        await Assert.That(CriteriaCatalogue.Judge(uneven, LayoutCriteria.WoolSpawnRatio).Single().Met).IsFalse();
        foreach (var criterion in new[] { LayoutCriteria.FarthestWoolFromCrossing, LayoutCriteria.WoolCrossingRatio, LayoutCriteria.WoolFrontBalance })
            await Assert.That(CriteriaCatalogue.Judge(uneven, criterion)).IsEmpty().Because("the board has no crossing");

        var even = Context(Lane().Spawn(LaneRoom, new Pt(5, 9, 25), 180, Side.North)
            .Wool(LaneRoom, new Pt(5, 9, 5), "red").Wool(LaneRoom, new Pt(5, 9, 45), "orange"));
        await Assert.That(Measured(even, LayoutCriteria.WoolSpawnRatio)).IsEqualTo(1);
        await Assert.That(CriteriaCatalogue.Judge(even, LayoutCriteria.WoolSpawnRatio).Single().Met).IsTrue();
    }

    [Test]
    public async Task The_wools_of_two_teams_are_not_compared()
    {
        var board = Context(Lane().Spawn(LaneRoom, new Pt(5, 9, 2.5), 180, Side.North)
            .Wool(LaneRoom, new Pt(5, 9, 22.5), "red").Wool(LaneRoom, new Pt(5, 9, 47.5), "orange")
            .With(intent => intent with
            {
                Spawns = [intent.Spawns[0], intent.Spawns[0] with { Id = "other", Team = "other" }],
                Wools = [intent.Wools![0], intent.Wools[1] with { Owner = "other" }],
            }));

        await Assert.That(CriteriaCatalogue.Judge(board, LayoutCriteria.WoolSpawnSpread)).IsEmpty();
        await Assert.That(Judge.Ask(board, LayoutCriteria.WoolSpawnRatio).Select(judged => judged.Met)).IsEquivalentTo([true, true]);
    }

    [Test]
    public async Task The_wools_of_a_team_are_compared_by_their_walks_to_the_crossing()
    {
        // The crossing runs along z 10: one wool stands 36 blocks from it, the other 6.
        var board = Context(new TestBoard().Land(-30, 10, 30, 50, 9).Build(new Rectangle(-30, -10, 30, 10))
            .Spawn(new Rectangle(-4, 38, 4, 46), new Pt(0.5, 9, 42.5), 180, Side.North)
            .Wool(new Rectangle(20, 40, 30, 50), new Pt(25.5, 9, 45.5), "red").Wool(new Rectangle(-30, 10, -20, 20), new Pt(-24.5, 9, 15.5), "orange"), 1);

        await Assert.That(Measured(board, LayoutCriteria.FarthestWoolFromCrossing)).IsEqualTo(36);
        await Assert.That(Measured(board, LayoutCriteria.WoolCrossingRatio)).IsEqualTo(6);
        await Assert.That(Measured(board, LayoutCriteria.WoolSpawnSpread)).IsEqualTo(11);
        await Assert.That(Measured(board, LayoutCriteria.WoolFrontBalance)).IsEqualTo(41);
    }

    [Test]
    public async Task A_teaching_board_meets_every_criterion_on_its_wools()
    {
        var space = BoardTestSupport.FixtureSpace("isolated-spawn");
        foreach (var criterion in OfWools.Append(LayoutCriteria.SharedAttackWay))
            await Assert.That(Judge.Ask(space, criterion).Select(judged => judged.Met)).IsEquivalentTo([true]).Because(criterion.Name);
    }

    [Test]
    public async Task Ground_that_leads_nowhere_lies_off_every_way()
    {
        var spent = Context(Lane().Spawn(LaneRoom, new Pt(5, 9, 2.5), 180, Side.North).Wool(LaneRoom, new Pt(5, 9, 47.5)));
        var spur = Context(Lane().Land(10, 10, 50, 40, 9).Spawn(LaneRoom, new Pt(5, 9, 2.5), 270, Side.East).Wool(LaneRoom, new Pt(5, 9, 47.5)));

        await Assert.That(Measured(spent, LayoutCriteria.GroundOffWays)).IsEqualTo(0);
        var off = CriteriaCatalogue.Judge(spur, LayoutCriteria.GroundOffWays).Single();
        await Assert.That(off.Met).IsFalse();
        await Assert.That(off.Where.All(block => block.X >= 10)).IsTrue();
        await Assert.That(off.Raised().Blocks!.PlaceCount).IsEqualTo(1);
        await Assert.That(CriteriaCatalogue.Judge(Context(Lane()), LayoutCriteria.GroundOffWays)).IsEmpty().Because("the board states no goal");
    }

    [Test]
    public async Task A_control_point_draws_ways_as_a_wool_does()
    {
        var board = Context(Lane().Land(10, 10, 50, 40, 9).Spawn(LaneRoom, new Pt(5, 9, 2.5), 270, Side.East)
            .With(intent => intent with { ControlPoints = [new ControlPointIntent { Stamp = new PieceId(PieceKinds.ControlPoint, "0", 0), Anchor = new Pt(45, 9, 25) }] }));

        var ways = WayGround.Between(board)!;
        await Assert.That(ways.Places.Select(place => place.Kind)).IsEquivalentTo([PieceKinds.Spawn, PieceKinds.ControlPoint]);
        await Assert.That(WayGround.Off(board)!.Value.Off.Contains(45, 25)).IsFalse();
        await Assert.That(WayGround.Off(board)!.Value.Off.Contains(5, 47)).IsTrue();
    }

    [Test]
    public async Task A_board_with_a_score_box_for_its_only_goal_has_ways()
    {
        var board = Context(Lane().Land(10, 10, 50, 40, 9).Spawn(LaneRoom, new Pt(5, 9, 2.5), 270, Side.East)
            .With(intent => intent with { ScoreBoxes = [new ScoreBoxIntent { Stamp = new PieceId(PieceKinds.ScoreBox, "0", 0), Box = new BlockCuboid(43, 9, 23, 47, 11, 27) }] }));

        await Assert.That(WayGround.Between(board)!.Places.Select(place => place.Kind)).IsEquivalentTo([PieceKinds.Spawn, PieceKinds.ScoreBox]);
        await Assert.That(WayGround.Off(board)!.Value.Off.Contains(45, 25)).IsFalse();
        await Assert.That(WayGround.Off(board)!.Value.Off.Contains(5, 47)).IsTrue();
    }

    [Test]
    [Arguments(PieceKinds.Tree, WayGround.UsedBeside)]
    [Arguments(PieceKinds.Boulder, WayGround.UsedBeside)]
    [Arguments(PieceKinds.House, WayGround.UsedBeside)]
    [Arguments(PieceKinds.Object, WayGround.UsedBeside)]
    [Arguments(PieceKinds.Stroke, 0)]
    [Arguments(PieceKinds.Fluid, -1)]
    public async Task Ground_under_a_path_and_near_what_stands_is_not_off_every_way(string kind, int reach)
    {
        var record = new WorldProvenance();
        record.Lay(40, 25, 9, 12, new PieceId(kind, "0", 0));
        var bare = Context(Lane().Land(10, 10, 50, 40, 9).Spawn(LaneRoom, new Pt(5, 9, 2.5), 270, Side.East).Wool(LaneRoom, new Pt(5, 9, 47.5)));
        var dressed = bare with { Record = record, Layout = null };

        var (off, ground) = WayGround.Off(bare)!.Value;
        var (left, still) = WayGround.Off(dressed)!.Value;
        await Assert.That(off.Contains(40, 25)).IsTrue();
        await Assert.That(left.Equals(Columns.Of(off.Where(column => column.StepsTo(new Column(40, 25)) > reach)))).IsTrue();
        await Assert.That(still).IsEqualTo(ground);
    }

    // A lane from the crossing to a spawn, its wool room beside the lane, turned half round for the other team.
    private static TestBoard Rooms(bool backRoad)
    {
        var (spawn, room) = (new Rectangle(-10, -70, 10, -55), new Rectangle(-30, -55, -10, -35));
        var board = new TestBoard().Land(-10, -70, 10, 0, 9).Land(-30, -55, -10, -35, 9);
        if (backRoad) board.Land(-30, -70, -10, -55, 9);
        return board.Spawn(spawn, new Pt(-8, 9, -69), backRoad ? 45 : 0, backRoad ? [Side.South, Side.West] : [Side.South])
            .Wool(room, new Pt(-20, 9, -45), backRoad ? [Side.East, Side.North] : [Side.East]);
    }

    [Test]
    public async Task A_defence_with_a_road_of_its_own_shares_less_of_it_with_the_attack()
    {
        var one = Measured(Context(Rooms(backRoad: false)), LayoutCriteria.SharedAttackWay);
        var own = Measured(Context(Rooms(backRoad: true)), LayoutCriteria.SharedAttackWay);

        await Assert.That(one!.Value).IsGreaterThan(0);
        await Assert.That(own!.Value).IsLessThan(one.Value);

        var alone = Context(Lane().Spawn(LaneRoom, new Pt(5, 9, 2.5), 180, Side.North).Wool(LaneRoom, new Pt(5, 9, 47.5)));
        await Assert.That(CriteriaCatalogue.Judge(alone, LayoutCriteria.SharedAttackWay)).IsEmpty().Because("no team attacks");
    }
}
