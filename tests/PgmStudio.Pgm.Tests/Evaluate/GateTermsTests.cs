using PgmStudio.Build.Composition.Evaluate;
using PgmStudio.Build.Composition.Evaluate.Terms;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Tests;

namespace PgmStudio.Pgm.Tests.Evaluate;

/// <summary>
/// Each hard gate term in isolation, at its boundary — synthetic boards that carry exactly the one property the
/// term reads. Their collective behaviour is proven separately (byte-identical
/// composed output across the sweep); these pin each term one at a time so a future change is caught locally.
/// </summary>
public sealed class GateTermsTests
{
    private static EvalContext Ctx(TestBoard board, int cell) => BoardTestSupport.SketchContext(board, cell: cell);

    private static readonly Rectangle Square = new(0, 0, 2, 2);

    // ── StructuralIntegrity (STRUCT) ────────────────────────────────────────────────────────────────────

    [Test]
    public async Task Structural_integrity_fires_on_a_board_with_no_spawn()
    {
        var ctx = Ctx(new TestBoard("none").Land(0, 0, 2, 2, 9).Wool(Square, new Pt(1, 9, 1)), cell: 1);
        var score = new StructuralIntegrity().Measure(ctx);
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("STRUCT");
        await Assert.That(score.Violation!.Message).Contains("no spawn");
    }

    [Test]
    public async Task Structural_integrity_is_clean_on_a_board_with_a_spawn_and_a_wool()
    {
        var ctx = Ctx(new TestBoard("none").Land(0, 0, 2, 2, 9)
            .Spawn(Square, new Pt(1, 9, 1), 180, Side.North).Wool(Square, new Pt(1, 9, 1)), cell: 1);
        await Assert.That(new StructuralIntegrity().Measure(ctx).Violation).IsNull();
    }

    // ── landMeetsByEdge (PC-C) and corridorWidth (G2) ────────────────────────────────────────────────────────────────

    [Test]
    public async Task Corridor_width_fires_on_a_narrow_zone()
    {
        // cell 5, a 1×3-cell zone is 5 blocks wide < the 10-block corridor minimum → G2 lint present.
        var ctx = Ctx(new TestBoard("none").Land(0, 0, 20, 20, 9).Build(new Rectangle(0, 0, 5, 15)), cell: 5);
        var score = new CriterionTerm(LayoutCriteria.CorridorWidth).Measure(ctx);
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("G2");
        await Assert.That(score.Violation!.Subjects).Contains("build-1");
    }

    [Test]
    public async Task Land_meeting_at_a_corner_alone_is_rejected()
    {
        // two pieces meeting at a single corner in separate land components → rejected.
        var ctx = Ctx(new TestBoard("none").Land(0, 0, 10, 10, 9).Land(10, 10, 20, 20, 9), cell: 5);
        await Assert.That(new CriterionTerm(LayoutCriteria.LandMeetsByEdge).Measure(ctx).Violation).IsNotNull();
    }

    [Test]
    public async Task Corridor_width_is_clean_when_the_zone_meets_the_corridor_minimum()
    {
        // a 2×3-cell zone is 10 blocks wide = the corridor minimum → no G2.
        var ctx = Ctx(new TestBoard("none").Land(0, 0, 20, 20, 9).Build(new Rectangle(0, 0, 10, 15)), cell: 5);
        await Assert.That(new CriterionTerm(LayoutCriteria.CorridorWidth).Measure(ctx).Violation).IsNull();
    }

    // ── voidHop (G5) ─────────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task Gap_hop_band_fires_on_a_gap_wider_than_twenty()
    {
        // two pieces 25 blocks apart, bridged by one zone spanning both → an out-of-band 25-block hop.
        var ctx = Ctx(new TestBoard("none").Land(0, 0, 10, 10, 9).Land(35, 0, 45, 10, 9)
            .Build(new Rectangle(0, 0, 45, 10)), cell: 1);
        var score = new CriterionTerm(LayoutCriteria.VoidHop).Measure(ctx);
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("G5");
        await Assert.That(score.Violation!.Message).Contains("25 blocks");
    }

    /// <summary>Two pieces that meet only at a corner are separate ground with no void between them, so there
    /// is no hop to judge.</summary>
    [Test]
    public async Task Gap_hop_band_does_not_judge_pieces_that_touch()
    {
        var ctx = Ctx(new TestBoard("none").Land(0, 0, 10, 10, 9).Land(10, 10, 20, 20, 9)
            .Build(new Rectangle(0, 0, 20, 20)), cell: 1);
        await Assert.That(new CriterionTerm(LayoutCriteria.VoidHop).Measure(ctx).Violation).IsNull();
    }

    [Test]
    public async Task Gap_hop_band_is_clean_on_a_seed_with_in_band_hops()
    {
        var ctx = BoardTestSupport.SketchFixture("two-teams-two-wools");
        await Assert.That(new CriterionTerm(LayoutCriteria.VoidHop).Measure(ctx).Violation).IsNull();
    }

    // ── BandWoolClearance (BZ6) ─────────────────────────────────────────────────────────────────────────

    // A rot_180 board whose mid band joins the two fronts, with the wool's room `roomZ` blocks up the team's ground.
    private static EvalContext Banded(int roomZ) => Ctx(new TestBoard()
        .Land(-10, 5, 10, 35, 9)
        .Build(new Rectangle(-10, -5, 10, 5))
        .Spawn(new Rectangle(-5, 28, 5, 34), new Pt(0, 9, 31), 180, Side.North)
        .Wool(new Rectangle(-3, roomZ, 3, roomZ + 6), new Pt(0, 9, roomZ + 3)), cell: 1);

    [Test]
    public async Task Band_wool_clearance_fires_when_the_band_comes_near_a_wool()
    {
        var score = new BandWoolClearance().Measure(Banded(roomZ: 6));
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("BZ6");
        await Assert.That(score.Violation!.Message).Contains("1 block from the room");
    }

    [Test]
    public async Task Band_wool_clearance_is_clean_ten_blocks_clear_of_the_band()
    {
        await Assert.That(new BandWoolClearance().Measure(Banded(roomZ: 18)).Violation).IsNull();
    }

    // ── SpawnWoolFloor (WL2, surface distance) ──────────────────────────────────────────────────────────

    [Test]
    public async Task Spawn_wool_floor_fires_when_the_wool_hugs_the_spawn()
    {
        // spawn and wool on one lane, ~10 blocks apart by surface path (cell 5) < WL2's 20-block floor.
        var ctx = Ctx(new TestBoard("none").Land(0, 0, 10, 20, 9)
            .Spawn(new Rectangle(0, 0, 10, 20), new Pt(5, 9, 0), 180, Side.North)
            .Wool(new Rectangle(0, 0, 10, 20), new Pt(5, 9, 10)), cell: 5);
        var score = new SpawnWoolFloor().Measure(ctx);
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("WL2");
    }

    [Test]
    public async Task Spawn_wool_floor_is_clean_when_far_enough()
    {
        // 5 cells = 25 blocks by surface path ≥ the 20-block floor.
        var ctx = Ctx(new TestBoard("none").Land(0, 0, 10, 35, 9)
            .Spawn(new Rectangle(0, 0, 10, 35), new Pt(5, 9, 0), 180, Side.North)
            .Wool(new Rectangle(0, 0, 10, 35), new Pt(5, 9, 25)), cell: 5);
        await Assert.That(new SpawnWoolFloor().Measure(ctx).Violation).IsNull();
    }


    // ── spawnFromCrossing (SP10) and woolOffCrossing (WL19) ───────────────

    // one lane off a mid band, spawn and wool at block offsets along it (cell 4: the lane starts 4 blocks past
    // the band's edge)
    private static EvalContext Lane(int spawnAt, int woolAt)
    {
        var lane = new Rectangle(-8, 4, 8, 100);
        return Ctx(new TestBoard()
            .Land(-8, 4, 8, 100, 9)
            .Build(new Rectangle(-8, -4, 8, 4))
            .Spawn(lane, new Pt(0, 9, 4 + spawnAt), 180, Side.North)
            .Wool(lane, new Pt(0, 9, 4 + woolAt)), cell: 4);
    }

    [Test]
    public async Task Spawn_front_floor_fires_on_a_spawn_that_walks_straight_onto_the_crossing()
    {
        var near = new CriterionTerm(LayoutCriteria.SpawnFromCrossing).Measure(Lane(spawnAt: 30, woolAt: 90));
        await Assert.That(near.Violation).IsNotNull();
        await Assert.That(near.Violation!.RuleId).IsEqualTo("SP10");
        await Assert.That(new CriterionTerm(LayoutCriteria.SpawnFromCrossing).Measure(Lane(spawnAt: 90, woolAt: 70)).Violation).IsNull();
    }

    [Test]
    public async Task Wool_front_floor_fires_on_a_wool_beside_the_crossing()
    {
        var near = new CriterionTerm(LayoutCriteria.WoolOffCrossing).Measure(Lane(spawnAt: 90, woolAt: 20));
        await Assert.That(near.Violation).IsNotNull();
        await Assert.That(near.Violation!.RuleId).IsEqualTo("WL19");
        await Assert.That(new CriterionTerm(LayoutCriteria.WoolOffCrossing).Measure(Lane(spawnAt: 90, woolAt: 70)).Violation).IsNull();
    }

    [Test]
    public async Task The_wool_floor_binds_the_composer_alone_and_the_spawn_floor_a_drawn_map_too()
    {
        var wool = Lane(spawnAt: 90, woolAt: 40);
        List<string> Broken(EvalContext board, EvaluationProfile profile) =>
            [.. LayoutEvaluator.Evaluate(board, profile).Terms.Select(term => term.Violation?.RuleId).OfType<string>()];
        await Assert.That(Broken(wool, EvaluationProfile.Composer)).Contains("WL19").And.DoesNotContain("SP10");
        await Assert.That(Broken(wool, EvaluationProfile.Default)).DoesNotContain("WL19");
        await Assert.That(Broken(Lane(spawnAt: 30, woolAt: 90), EvaluationProfile.Default)).Contains("SP10");
    }

    // ── WoolRoomSpawnSeam (WL14) ───────────────────────────────────────────────────────────────────────

    // Two wool rooms flanking the spawn in one row, cell 4. `between` is the cell width of a plain run piece
    // standing between the spawn and each room; 0 puts the rooms edge to edge with the spawn.
    private static TestBoard Flanked(int between)
    {
        const int cell = 4, minZ = -104, maxZ = -88;
        var west = new Rectangle((-13 - between) * cell, minZ, (-8 - between) * cell, maxZ);
        var yard = new Rectangle(-8 * cell, minZ, -1 * cell, maxZ);
        var east = new Rectangle((-1 + between) * cell, minZ, (4 + between) * cell, maxZ);
        return new TestBoard("none")
            .Land((int)west.MinX, minZ, (int)east.MaxX, maxZ, 9)
            .Spawn(yard, new Pt(yard.MinX + 14, 9, -96), 180, Side.West, Side.East)
            .Wool(west, new Pt(west.MinX + 10, 9, -96), "red", Side.East)
            .Wool(east, new Pt(east.MinX + 10, 9, -96), "orange", Side.West);
    }

    [Test]
    public async Task A_wool_room_sharing_an_edge_with_its_spawn_is_invalid()
    {
        var evaluation = LayoutEvaluator.Evaluate(BoardTestSupport.SketchContext(Flanked(between: 0), cell: 4), EvaluationProfile.Default);
        await Assert.That(evaluation.IsValid).IsFalse();
        var seam = evaluation.Violations.SingleOrDefault(v => v.TermId == "wool-room-spawn-seam");
        await Assert.That(seam).IsNotNull();
        await Assert.That(seam!.RuleId).IsEqualTo("WL14");
        await Assert.That(seam.Subjects).Contains("spawn-red");
    }

    [Test]
    public async Task A_run_piece_between_the_wool_room_and_its_spawn_is_valid()
    {
        var evaluation = LayoutEvaluator.Evaluate(BoardTestSupport.SketchContext(Flanked(between: 4), cell: 4), EvaluationProfile.Default);
        var seam = evaluation.Terms.SingleOrDefault(t => t.TermId == "wool-room-spawn-seam");
        await Assert.That(seam).IsNotNull();
        await Assert.That(seam!.Violation).IsNull();
        await Assert.That(evaluation.IsValid).IsTrue();
    }
}
