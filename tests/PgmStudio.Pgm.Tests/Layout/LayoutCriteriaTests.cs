using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Pgm.Tests.Layout;

/// <summary>The criteria on the regions of the board, judged on the regions a sketch makes.</summary>
public sealed class LayoutCriteriaTests
{
    private static List<Judgement> Asked(Space board, Criterion criterion, double low, double high) =>
        [.. Judge.Ask(board, criterion with { Limits = [new Limit("test", low, high, criterion.Limits[0].Unit)] })];

    private static double? Measured(Space board, Criterion criterion) =>
        Asked(board, criterion, -2, -1) is [var judged, ..] ? judged.Measured : null;

    private static TestBoard Ground() => new TestBoard("none").Land(0, 0, 30, 30, 9);

    [Test]
    public async Task Each_count_fires_past_its_limit_and_says_what_it_counted()
    {
        var shared = BoardTestSupport.FixtureSpace("two-teams-one-wool");
        await Assert.That(Asked(shared, LayoutCriteria.SharedSteppingStones, 0, 0).Single().Met).IsFalse();
        await Assert.That(Measured(BoardTestSupport.FixtureSpace("isolated-spawn"), LayoutCriteria.TeamSideCuts)).IsEqualTo(2);
        await Assert.That(Measured(BoardTestSupport.FixtureSpace("isolated-spawn"), LayoutCriteria.CrossingCount)).IsEqualTo(1);
        await Assert.That(Measured(BoardTestSupport.FixtureSpace("four-teams-quarter-turn"), LayoutCriteria.FrontLineCount)).IsEqualTo(2);

        var holes = Asked(BoardTestSupport.FixtureSpace("two-teams-two-wools"), LayoutCriteria.HoleCount, 0, 0).Single();
        await Assert.That(holes.Measured).IsEqualTo(2);
        await Assert.That(holes.Says).StartsWith("the map has 2 of the region hole");
    }

    [Test]
    public async Task A_board_without_a_region_of_the_word_is_not_asked_how_many_it_has()
    {
        var board = BoardTestSupport.DrawnSpace(Ground(), 1);
        foreach (var criterion in new[] { LayoutCriteria.CrossingCount, LayoutCriteria.TeamSideCuts, LayoutCriteria.HoleCount, LayoutCriteria.FrontLineCount, LayoutCriteria.FrontLineWidth, LayoutCriteria.LaneWidth, LayoutCriteria.LaneLength, LayoutCriteria.MiddleZoneWidth, LayoutCriteria.MiddleZoneLength, LayoutCriteria.FrontLineNarrow, LayoutCriteria.FrontLineShare, LayoutCriteria.HoleWidth, LayoutCriteria.TeamGapWidth, LayoutCriteria.VoidHop, LayoutCriteria.CorridorWidth, LayoutCriteria.ApproachWallMouth, LayoutCriteria.SpawnFromCrossing, LayoutCriteria.WoolFromCrossing })
            await Assert.That(CriteriaCatalogue.Judge(board, criterion)).IsEmpty().Because(criterion.Name);
    }

    [Test]
    public async Task The_widest_front_line_is_held_on_a_map_with_wools_and_not_on_one_with_monuments()
    {
        var wool = BoardTestSupport.FixtureSpace("rotate-wide-frontline");
        var destroy = BoardTestSupport.FixtureSpace("rotate-wide-frontline", change: intent => intent with
        {
            Wools = [],
            Destroyables = [new DestroyableIntent
            {
                Id = "d", Owner = intent.Teams![0].Id, Anchor = intent.Spawns[0].Point,
                Stamp = new PieceId("destroyable", "d", 0),
            }],
        });

        var judged = Asked(wool, LayoutCriteria.FrontLineWidth, 0, 1).Single();
        await Assert.That(judged.Subject.Word).IsEqualTo(BoardRegions.FrontLine);
        await Assert.That(judged.Measured).IsEqualTo(60);
        await Assert.That(CriteriaCatalogue.Judge(destroy, LayoutCriteria.FrontLineWidth)).IsEmpty();
        await Assert.That(CriteriaCatalogue.Judge(destroy, LayoutCriteria.FrontLineCount)).IsNotEmpty();
    }

    // A block of land with a lane leaving it eastward, narrowed to a neck halfway, and the room at its end.
    private static Space Lane(int width, int length, int neck)
    {
        const int from = 40;
        var room = new Rectangle(from + length, 10, from + length + 10, 10 + width);
        return BoardTestSupport.DrawnSpace(new TestBoard("none")
            .Land(0, 0, from, 40, 9).Land(from, 10, from + length / 2, 10 + width, 9)
            .Land(from + length / 2, 10, from + length / 2 + 4, 10 + neck, 9).Land(from + length / 2 + 4, 10, from + length + 10, 10 + width, 9)
            .Spawn(new Rectangle(0, 30, 8, 38), new Pt(4, 9, 34), 180, Side.North)
            .Wool(room, new Pt(room.MinX + 5, 9, 10 + width / 2.0))
            .Build(new Rectangle(0, -10, 40, 0)), 1);
    }

    [Test]
    public async Task A_lane_is_as_wide_as_its_narrowest_place_and_as_long_as_the_walk_through_it()
    {
        var even = Lane(12, 40, 12);
        await Assert.That(Measured(even, LayoutCriteria.LaneWidth)!.Value).IsEqualTo(12).Within(1e-6);
        await Assert.That(Measured(even, LayoutCriteria.LaneLength)!.Value).IsBetween(39, 41);
        await Assert.That(CriteriaCatalogue.Judge(even, LayoutCriteria.LaneWidth, LayoutCriteria.LaneLength).All(judged => judged.Met)).IsTrue();

        var pinched = CriteriaCatalogue.Judge(Lane(12, 40, 4), LayoutCriteria.LaneWidth).Single();
        await Assert.That(pinched.Measured!.Value).IsEqualTo(4).Within(1e-6);
        await Assert.That(pinched.Met).IsFalse();
        await Assert.That(CriteriaCatalogue.Judge(Lane(12, 90, 12), LayoutCriteria.LaneLength).Single().Met).IsFalse();
    }

    // Two sides of a map turned half round, joined by a zone of 4 by 20 or 16 by 8 cells of 4 blocks, for 30 players.
    private static Space Band(int x, int z, int width, int depth)
    {
        const int cell = 4;
        var piece = new Rectangle(x * cell, (z + depth) * cell, (x + width) * cell, (z + depth + 4) * cell);
        return BoardTestSupport.DrawnSpace(new TestBoard()
            .With(intent => intent with { MaxPlayers = 30 })
            .Land((int)piece.MinX, (int)piece.MinZ, (int)piece.MaxX, (int)piece.MaxZ, 9)
            .Build(new Rectangle(x * cell, z * cell, (x + width) * cell, (z + depth) * cell))
            .Spawn(piece, new Pt(piece.MinX + 8, 9, piece.MinZ + 8), 180, Side.North), cell);
    }

    [Test]
    public async Task A_middle_zone_is_held_to_the_width_its_players_need_and_to_twice_its_width()
    {
        // 16 blocks wide where 30 players need 40, and 80 long
        var thin = Band(-2, -10, 4, 20);
        await Assert.That(CriteriaCatalogue.Judge(thin, LayoutCriteria.MiddleZoneWidth).Single().Measured).IsEqualTo(0.4);
        await Assert.That(CriteriaCatalogue.Judge(thin, LayoutCriteria.MiddleZoneLength).Single().Measured).IsEqualTo(5);

        var wide = Band(-8, -4, 16, 8);
        await Assert.That(CriteriaCatalogue.Judge(wide, LayoutCriteria.MiddleZoneWidth, LayoutCriteria.MiddleZoneLength).All(judged => judged.Met)).IsTrue();
    }

    // Two islands of two teams, half turned, 60 blocks wide, with a zone of the stated width over the void between them.
    private static TestBoard Facing(int zone, int gap = 20) => new TestBoard()
        .Land(-30, gap / 2, 30, gap / 2 + 40, 9)
        .Spawn(new Rectangle(-4, gap / 2 + 28, 4, gap / 2 + 36), new Pt(0, 9, gap / 2 + 32), 180, Side.North)
        .Wool(new Rectangle(20, gap / 2 + 30, 30, gap / 2 + 40), new Pt(25, 9, gap / 2 + 35))
        .Build(new Rectangle(-zone / 2, -gap / 2, zone / 2, gap / 2));

    [Test]
    [Arguments(10, false, false)]
    [Arguments(18, true, false)]
    [Arguments(30, true, true)]
    public async Task A_front_line_is_held_to_its_own_width_and_to_its_share_of_the_side(int zone, bool wideEnough, bool shareEnough)
    {
        var space = BoardTestSupport.DrawnSpace(Facing(zone), 1);
        await Assert.That(Judged(space, LayoutCriteria.FrontLineNarrow)).IsEqualTo((wideEnough, wideEnough ? null : zone));
        await Assert.That(Judged(space, LayoutCriteria.FrontLineShare)).IsEqualTo((shareEnough, shareEnough ? null : Math.Round(zone / 60.0, 3)));
    }

    // Two islands of two teams with two arms each toward the other: 10 blocks and the stated width, half turned or mirrored.
    [Test]
    [Arguments(20, "rot_180", null)]
    [Arguments(20, "mirror_z", 10.0)]
    [Arguments(12, "rot_180", 12.0)]
    public async Task A_narrow_front_line_is_fine_where_it_faces_a_wider_one(int wide, string mode, double? found)
    {
        var board = new TestBoard(mode).Land(-20, 20, 20, 50, 9).Land(-20, 10, -10, 20, 9).Land(20 - wide, 10, 20, 20, 9)
            .Spawn(new Rectangle(-4, 38, 4, 46), new Pt(0, 9, 42), 180, Side.North)
            .Wool(new Rectangle(10, 40, 20, 50), new Pt(15, 9, 45))
            .Build(new Rectangle(-20, -10, 20, 10));
        var failed = CriteriaCatalogue.Judge(BoardTestSupport.DrawnSpace(board, 1), LayoutCriteria.FrontLineNarrow).Where(judged => !judged.Met);
        await Assert.That(failed.Select(judged => judged.Measured).SingleOrDefault()).IsEqualTo(found);
    }

    [Test]
    [Arguments(12, false)]
    [Arguments(20, true)]
    [Arguments(42, false)]
    public async Task The_sides_of_two_teams_lie_fifteen_to_forty_blocks_apart(int gap, bool met)
    {
        var space = BoardTestSupport.DrawnSpace(Facing(30, gap), 1);
        await Assert.That(Judged(space, LayoutCriteria.TeamGapWidth)).IsEqualTo((met, met ? null : gap));
        await Assert.That(CriteriaCatalogue.Judge(space, LayoutCriteria.VoidHop)).IsEmpty();
    }

    [Test]
    [Arguments(8, 30, false)]
    [Arguments(14, 30, true)]
    public async Task A_hole_is_held_at_its_narrowest_and_once_for_all_its_images(int across, int along, bool met)
    {
        var (minX, minZ) = (-along / 2, 22);
        var board = new TestBoard()
            .Land(-30, 10, 30, minZ, 9).Land(-30, minZ, minX, minZ + across, 9).Land(minX + along, minZ, 30, minZ + across, 9).Land(-30, minZ + across, 30, 60, 9)
            .Spawn(new Rectangle(-4, 50, 4, 58), new Pt(0, 9, 54), 180, Side.North)
            .Build(new Rectangle(-15, -10, 15, 10));
        await Assert.That(Judged(BoardTestSupport.DrawnSpace(board, 1), LayoutCriteria.HoleWidth)).IsEqualTo((met, met ? null : across));
    }

    // Whether the one judgement is met, and what it measured where it is not.
    private static (bool Met, double? Measured) Judged(Space space, Criterion criterion)
    {
        var judged = CriteriaCatalogue.Judge(space, criterion).Single();
        return (judged.Met, judged.Measured);
    }

    [Test]
    public async Task Build_regions_and_water_lanes_are_held_to_their_shorter_side_and_an_image_is_not_asked_again()
    {
        var board = BoardTestSupport.DrawnSpace(new TestBoard().Land(20, 20, 60, 60, 9).With(intent => intent with
        {
            Build = new BuildIntent { Areas = [PieceArea.Rectangle(0, 20, 20, 30, "wide"), PieceArea.Rectangle(-20, -30, 0, -20, "image"), PieceArea.Rectangle(60, 20, 65, 60, "narrow")] },
            WaterLanes = new WaterLaneIntent { Rects = [PieceArea.Rectangle(30, 60, 50, 67, "water")] },
        }), 1);

        var judged = CriteriaCatalogue.Judge(board, LayoutCriteria.CorridorWidth);

        await Assert.That(judged.Select(one => one.Subject.ToString())).IsEquivalentTo(["wide", "narrow", "water"]);
        await Assert.That(judged.Where(one => !one.Met).Select(one => one.Says!)).IsEquivalentTo(
        [
            "build region 'narrow' is 5 blocks across its shorter side, at least 10",
            "water lane 'water' is 7 blocks across its shorter side, at least 10",
        ]);
    }

    // Land 20 blocks deep and a wall across it.
    private static Judgement Walled(params int[][] line) => CriteriaCatalogue.Judge(BoardTestSupport.DrawnSpace(
        new TestBoard("none").Land(30, -10, 60, 10, 8).With(intent => intent with
        {
            Structures = new StructureIntent { Walls = [new WallStructure(line, 12, Id: "wall")] },
        }), 1), LayoutCriteria.ApproachWallMouth).Single();

    [Test]
    public async Task An_approach_wall_is_held_to_the_ground_on_both_its_faces()
    {
        await Assert.That(Walled([40, -15], [40, 15]).Met).IsTrue()
            .Because("the wall is longer than the land it crosses, which is 20 blocks deep");
        await Assert.That(Walled([40, -3], [40, 3]).Measured).IsEqualTo(6);
        await Assert.That(Walled([30, -10], [30, 10]).Measured).IsEqualTo(0)
            .Because("ground lies on one face alone");
        await Assert.That(Walled([40, -3], [45, 0], [40, 3]).Measured).IsEqualTo(6)
            .Because("a bent wall is asked as the line between its ends");
        await Assert.That(Walled([36, -4], [42, 2]).Measured).IsEqualTo(8);
    }
}
