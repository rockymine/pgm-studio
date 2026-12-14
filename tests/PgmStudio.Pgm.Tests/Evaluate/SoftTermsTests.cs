using PgmStudio.Pgm.Evaluate;
using PgmStudio.Pgm.Evaluate.Terms;
using PgmStudio.Pgm.Boards;

namespace PgmStudio.Pgm.Tests.Evaluate;

/// <summary>
/// The soft "feel" terms and the envelopes they score against. Each term is dormant without a band (no false
/// positives before the stats are generated), scores distance outside its authored band, and draws its metric.
/// </summary>
public sealed class SoftTermsTests
{
    private static EvalContext Ctx(string json, SeedEnvelopes envelopes) =>
        BoardTestSupport.SketchContext(json, envelopes);

    // two wools on one connected lane piece, ~15 blocks apart by surface path (cell 5) — below WL7's band low
    private const string CloseWoolsJson = """
        {"plan":2,"globals":{"cell":5,"symmetry":"none"},
         "pieces":[{"id":"lane","role":"piece","rect":[0,0,2,6]}],
         "placements":{"wools":[{"id":"w-a","piece":"lane","at":[5,5]},{"id":"w-b","piece":"lane","at":[5,20]}]}}
        """;

    // a straight lane with the spawn at one end and two wools at different depths — spawn→wool 20 and 45
    // blocks by traversal, so the spread is 25
    private const string UnbalancedWoolsJson = """
        {"plan":2,"globals":{"cell":5,"symmetry":"none"},
         "pieces":[{"id":"lane","role":"piece","rect":[0,0,2,10]}],
         "placements":{"spawns":[{"id":"s-red","piece":"lane","at":[5,2.5],"facing":"front"}],
                       "wools":[{"id":"w-near","piece":"lane","at":[5,22.5]},{"id":"w-far","piece":"lane","at":[5,47.5]}]}}
        """;

    /// <summary><b>The fill ratio is ground over the ground's own frame.</b> A build zone is buildable void
    /// rather than land: it fills no cell, so counting it in the frame divided the same ground by a bigger
    /// box and reported a sparser board than the one that exists. What the ratio measures is the land against
    /// the margin and the voids around it, and nothing stamped on the terrain is either.</summary>
    [Test]
    public async Task Fill_ratio_frames_on_the_ground_and_not_on_a_build_zone_reaching_past_it()
    {
        // A 4x4 cell block of land with a wool on it, and a build zone stretching four cells clear of it.
        const string board = """
        {"plan":2,"globals":{"cell":5,"symmetry":"none"},
         "pieces":[{"id":"land","role":"piece","rect":[0,0,4,4]}],
         "zones":[{"id":"bridge","rect":[4,0,4,4]}],
         "placements":{"wools":[{"piece":"land","at":[10,10]}]}}
        """;
        const string alone = """
        {"plan":2,"globals":{"cell":5,"symmetry":"none"},
         "pieces":[{"id":"land","role":"piece","rect":[0,0,4,4]}],
         "placements":{"wools":[{"piece":"land","at":[10,10]}]}}
        """;

        var withZone = new FillRatio().Value(Ctx(board, SeedEnvelopes.Default));
        var without  = new FillRatio().Value(Ctx(alone, SeedEnvelopes.Default));

        await Assert.That(withZone).IsNotNull();
        await Assert.That(withZone!.Value).IsEqualTo(1.0).Within(1e-9)
            .Because("the land fills its own frame completely, whatever the zone beside it covers");
        await Assert.That(withZone.Value).IsEqualTo(without!.Value).Within(1e-9);
    }

    [Test]
    public async Task Spawn_wool_spread_measures_the_per_wool_distance_spread()
    {
        var ctx = Ctx(UnbalancedWoolsJson, SeedEnvelopes.Default);
        var spread = new SpawnWoolSpread().Value(ctx);
        await Assert.That(spread).IsNotNull();
        await Assert.That(spread!.Value).IsEqualTo(25.0).Within(1e-9);
        // the size-independent factor read of the same pair: 45 ÷ 20
        var ratio = new SpawnWoolRatio().Value(ctx);
        await Assert.That(ratio).IsNotNull();
        await Assert.That(ratio!.Value).IsEqualTo(2.25).Within(1e-9);
        // no derivable front-front band on a symmetry-less lane — the triangle halves stay dormant, not wrong
        await Assert.That(new WoolFrontDistance().Value(ctx)).IsNull();
        await Assert.That(new WoolFrontBalance().Value(ctx)).IsNull();
        await Assert.That(new WoolFrontRatio().Value(ctx)).IsNull();
        await Assert.That(new WoolFrontRemoteness().Value(ctx)).IsNull();
    }

    /// <summary><b>A band never calls the ideal a fault.</b> Both wool ratios are max ÷ min, so 1 is two
    /// wools the same walk apart — the balance the rules ask for — while the band's lower edge is wherever
    /// the closest seed happened to land (1.031 for the spawn ratio). A board mirrored down its own team's
    /// middle measures exactly 1, and that is ordinary practice rather than a complaint.</summary>
    [Test]
    public async Task A_board_balanced_exactly_is_inside_the_band_its_seeds_never_reached()
    {
        // The same lane with the two wools at equal depth either side of the spawn, so both walks cost the
        // same and the ratio is exactly 1.
        const string mirrored = """
            {"plan":2,"globals":{"cell":5,"symmetry":"none"},
             "pieces":[{"id":"lane","role":"piece","rect":[0,0,2,10]}],
             "placements":{"spawns":[{"piece":"lane","at":[5,25],"facing":"front"}],
                           "wools":[{"piece":"lane","at":[5,5]},{"piece":"lane","at":[5,45]}]}}
            """;
        var ctx = Ctx(mirrored, SeedEnvelopes.Default);

        var ratio = new SpawnWoolRatio();
        await Assert.That(ratio.Value(ctx)).IsNotNull();
        await Assert.That(ratio.Value(ctx)!.Value).IsEqualTo(1.0).Within(1e-9);

        // The learned band starts above 1, and the term's own ideal is what brings its floor down.
        await Assert.That(SeedEnvelopes.Default["spawn-wool-ratio"]!.Value.Lo).IsGreaterThan(1.0);
        await Assert.That(ratio.Ideal).IsEqualTo(1.0);
        await Assert.That(ratio.Measure(ctx).Distance).IsEqualTo(0.0).Within(1e-9);
        await Assert.That(ratio.Measure(ctx).Violation).IsNull();
    }

    /// <summary>The ideal only ever lowers a floor: a ratio past the band's top is the imbalance both rules
    /// exist to catch, and it still scores.</summary>
    [Test]
    public async Task An_imbalanced_pair_still_violates_above_the_band()
    {
        var score = new SpawnWoolRatio().Measure(Ctx(UnbalancedWoolsJson, SeedEnvelopes.Default));

        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Distance).IsGreaterThan(0.0);
    }

    /// <summary>A soft term's finding is one sentence: the thing it measured by kind and id, the value in the unit
    /// its rule states, and the edge of the band it broke, written as the rule writes it.</summary>
    [Test]
    public async Task A_soft_finding_names_what_it_measured_and_the_edge_it_broke()
    {
        var ratio = new SpawnWoolRatio().Measure(Ctx(UnbalancedWoolsJson, SeedEnvelopes.Default)).Violation!;
        var pair = new WoolWoolDistance().Measure(Ctx(CloseWoolsJson, SeedEnvelopes.Default)).Violation!;

        await Assert.That(ratio.Message).Matches(
            @"^wool '[\w-]+' has \d+(\.\d+)? times the walking distance from the spawn that wool '[\w-]+' has, more than \d+(\.\d+)? times$");
        await Assert.That(pair.Message).Matches(
            @"^wools '[\w-]+' and '[\w-]+' have a walking distance of \d+(\.\d)? blocks between them, less than \d+ blocks$");
    }

    [Test]
    public async Task Triangle_terms_measure_the_teaching_seeds_and_score_them_inside_their_own_bands()
    {
        // the two-wool teaching seed carries a real band + spawn, so all three triangle terms measure; and a
        // teaching map sits inside the bands it taught, so each scores distance 0
        var ctx = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture("two-teams-two-wools.plan.json"), SeedEnvelopes.Default);
        foreach (SoftTerm term in new SoftTerm[]
                 {
                     new SpawnWoolSpread(), new WoolFrontDistance(), new WoolFrontBalance(),
                     new SpawnWoolRatio(), new WoolFrontRatio(), new WoolFrontRemoteness(),
                 })
        {
            await Assert.That(term.Value(ctx)).IsNotNull();
            await Assert.That(term.Measure(ctx).Distance).IsEqualTo(0.0).Within(1e-9);
        }
    }

    [Test]
    public async Task The_embedded_default_envelopes_load_the_generated_bands()
    {
        await Assert.That(SeedEnvelopes.Default.Bands).IsNotEmpty();
        await Assert.That(SeedEnvelopes.Default["fill-ratio"]).IsNotNull();
        await Assert.That(SeedEnvelopes.Default["wool-wool-distance"]).IsNotNull();
        await Assert.That(SeedEnvelopes.Default["spawn-wool-distance"]).IsNotNull();
        await Assert.That(SeedEnvelopes.Default["lane-width"]).IsNotNull();
        await Assert.That(SeedEnvelopes.Default["enclosed-void-count"]).IsNotNull();
        await Assert.That(SeedEnvelopes.Default["neutral-stepping-count"]).IsNotNull();
        await Assert.That(SeedEnvelopes.Default["band-count"]).IsNotNull();
        await Assert.That(SeedEnvelopes.Default["isolation-cut-count"]).IsNotNull();
        await Assert.That(SeedEnvelopes.Default["frontline-count"]).IsNotNull();
        await Assert.That(SeedEnvelopes.Default["frontline-width"]).IsNotNull();
        await Assert.That(SeedEnvelopes.Default["uncrossed-middle-void"]).IsNotNull();
    }

    [Test]
    public async Task Uncrossed_middle_void_fires_on_the_overstretched_middle_and_cites_ct9()
    {
        // the double frontline leaves a long contested middle void with no crossing route — the rotation failure.
        var ctx = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture("overstretched-middle-void.plan.json"), SeedEnvelopes.Default);
        var score = new UncrossedMiddleVoid().Measure(ctx);
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("CT9");
    }

    [Test]
    [Arguments("double-frontline-pocket-mid-internal-crossing")]
    [Arguments("double-frontline-pocket-mid-rotation-stone")]
    [Arguments("double-band-middle-void-no-steps")]
    public async Task Uncrossed_middle_void_is_clean_once_the_middle_is_crossable(string seed)
    {
        // each resolution supplies a crossing (bridge zone / rotation stone / move-closer) → no uncrossed void.
        var ctx = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture($"{seed}.plan.json"), SeedEnvelopes.Default);
        await Assert.That(new UncrossedMiddleVoid().Measure(ctx).Violation).IsNull();
    }

    [Test]
    public async Task Island_count_is_retired_from_the_catalogue()
    {
        await Assert.That(SeedEnvelopes.Default["island-count"]).IsNull();
        await Assert.That(LayoutEvaluator.AllTerms.Any(t => t.Id == "island-count")).IsFalse();
    }

    [Test]
    public async Task Neutral_stepping_count_fires_above_the_band_and_cites_ct4()
    {
        // two-teams-one-wool carries contested mid stones; scored against a no-stones band [0,0] → out of band.
        var env = SeedEnvelopes.Load("""{"neutral-stepping-count":[0,0]}""");
        var ctx = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture("two-teams-one-wool.plan.json"), env);
        var score = new NeutralSteppingCount().Measure(ctx);
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("CT4");
    }

    [Test]
    public async Task Isolation_cut_count_fires_above_the_band_and_cites_ct5()
    {
        // two-teams-two-wools cuts its team side (intra zones); scored against a no-cuts band [0,0] → out of band.
        var env = SeedEnvelopes.Load("""{"isolation-cut-count":[0,0]}""");
        var ctx = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture("two-teams-two-wools.plan.json"), env);
        var score = new IsolationCutCount().Measure(ctx);
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("CT5");
    }

    [Test]
    public async Task Band_count_reads_the_front_front_crossings()
    {
        // isolated-spawn is one channelled crossing → a single team↔team band (a shared count, not per-team).
        var ctx = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture("isolated-spawn.plan.json"), SeedEnvelopes.Default);
        await Assert.That(new BandCount().Value(ctx)).IsEqualTo(1.0);
    }

    [Test]
    public async Task Frontline_runs_read_isolated_spawn_straight_and_base_2island_offset()
    {
        // the derived frontline profile matches the authored examples: isolated-spawn's faces are flush-straight,
        // two-teams-one-wool's step (offset).
        var iso = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture("isolated-spawn.plan.json")).Board.FrontlineRuns;
        await Assert.That(iso).IsNotEmpty();
        await Assert.That(iso.All(r => r.Profile == "straight")).IsTrue();

        var island = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture("two-teams-one-wool.plan.json")).Board.FrontlineRuns;
        await Assert.That(island.Any(r => r.Profile == "offset")).IsTrue();
    }

    [Test]
    public async Task Frontline_count_fires_above_the_band_and_cites_fr4()
    {
        // four-teams-quarter-turn presents two faces per team; against a one-face band [0,1] → out of band.
        var env = SeedEnvelopes.Load("""{"frontline-count":[0,1]}""");
        var ctx = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture("four-teams-quarter-turn.plan.json"), env);
        var score = new FrontlineCount().Measure(ctx);
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("FR4");
    }

    [Test]
    public async Task Frontline_width_fires_above_the_band_and_cites_fr6()
    {
        // rotate-wide-frontline's broad face (12 cells) against a narrow band [1,2] → out of band.
        var env = SeedEnvelopes.Load("""{"frontline-width":[1,2]}""");
        var ctx = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture("rotate-wide-frontline.plan.json"), env);
        var score = new FrontlineWidth().Measure(ctx);
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("FR6");
    }

    [Test]
    public async Task Frontline_width_asks_nothing_of_a_board_played_for_destroy_goals()
    {
        // FR6's 6-8 cells is the wool board's figure. The same broad face on a board whose goals are
        // destroyables answers null — a destroy board's front is bounded by the ground its zone docks
        // (BZ9), not by a width — so it is neither scored nor banded.
        var wool = BoardModel.Parse(BoardTestSupport.ReadFixture("rotate-wide-frontline.plan.json"))!;
        await Assert.That(new FrontlineWidth().Value(BoardTestSupport.SketchContext(wool))).IsNotNull();

        var destroy = BoardModel.Parse(BoardTestSupport.ReadFixture("rotate-wide-frontline.plan.json"))!;
        destroy.Placements.Wools.Clear();
        destroy.Placements.Destroyables.Add(new DestroyableMarker { Id = "d", Piece = destroy.Pieces[0].Id });

        await Assert.That(new FrontlineWidth().Value(BoardTestSupport.SketchContext(destroy))).IsNull();
        await Assert.That(new FrontlineCount().Value(BoardTestSupport.SketchContext(destroy))).IsNotNull()
            .Because("FR4 counts a team's faces on any board; only the width cap is the wool board's");
    }

    [Test]
    public async Task Lane_width_fires_when_the_narrowest_lane_is_below_the_authored_band()
    {
        // a real seed's lane (10–20 blocks) scored against an absurd band [100,200] → far below → violation.
        var env = SeedEnvelopes.Load("""{"lane-width":[100,200]}""");
        var ctx = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture("two-teams-two-wools.plan.json"), env);
        var score = new LaneWidth().Measure(ctx);
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("LN1");
        await Assert.That(score.Distance).IsGreaterThan(0.0);
    }

    [Test]
    public async Task Lane_width_does_not_apply_without_a_wool_lane()
    {
        // no wools → no lane shapes → the metric does not apply → clean, not a violation.
        var ctx = Ctx("""
            {"plan":2,"globals":{"cell":5,"symmetry":"none"},
             "pieces":[{"id":"p","role":"piece","rect":[0,0,4,4]}]}
            """, SeedEnvelopes.Default);
        await Assert.That(new LaneWidth().Value(ctx)).IsNull();
        await Assert.That(new LaneWidth().Measure(ctx).Violation).IsNull();
    }

    [Test]
    public async Task Lane_length_reads_the_strip_of_one_width_that_leaves_the_ground()
    {
        // a 30-block square with a 10-wide strip leaving it 70 blocks east, and a 10-wide islet that joins nothing
        var ctx = Ctx("""
            {"plan":2,"globals":{"cell":1,"symmetry":"none"},
             "pieces":[{"id":"hub","role":"piece","rect":[0,0,30,30]},{"id":"lane","role":"piece","rect":[30,10,70,10]},
                       {"id":"islet","role":"piece","rect":[0,60,10,90]}]}
            """, SeedEnvelopes.Empty);
        var term = new LaneLength();
        await Assert.That(term.Value(ctx)).IsEqualTo(70);
        await Assert.That(term.Measure(ctx).Violation!.Finding.Rule).IsEqualTo("LN2");
    }

    [Test]
    public async Task Lane_length_is_held_to_the_authors_band()
    {
        await Assert.That(new LaneLength().AuthoredBand).IsEqualTo(new Band(20, 60));
        await Assert.That(new LaneLength().LearnsFromTraced).IsFalse();
    }

    [Test]
    public async Task Enclosed_void_count_fires_when_the_board_holes_leave_the_band()
    {
        // two-teams-two-wools derives two enclosed voids; scored against a no-holes band [0,0] → out of band → violation.
        var env = SeedEnvelopes.Load("""{"enclosed-void-count":[0,0]}""");
        var ctx = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture("two-teams-two-wools.plan.json"), env);
        var score = new EnclosedVoidCount().Measure(ctx);
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("CT8");
    }

    [Test]
    public async Task Spawn_wool_distance_fires_when_a_wool_hugs_the_spawn()
    {
        // spawn and wool on one lane piece, ~10 blocks apart by surface path — below WL2's band low.
        var score = new SpawnWoolDistance().Measure(Ctx("""
            {"plan":2,"globals":{"cell":5,"symmetry":"none"},
             "pieces":[{"id":"lane","role":"piece","rect":[0,0,2,4]}],
             "placements":{"spawns":[{"piece":"lane","at":[5,0],"facing":"front"}],
                           "wools":[{"piece":"lane","at":[5,10]}]}}
            """, SeedEnvelopes.Default));
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("WL13");
        await Assert.That(score.Violation!.Evidence!.OfType<EvidenceMeasure>().Any()).IsTrue();
    }

    [Test]
    public async Task Wool_wool_distance_fires_on_crammed_wools_and_draws_the_pair()
    {
        var score = new WoolWoolDistance().Measure(Ctx(CloseWoolsJson, SeedEnvelopes.Default));
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Distance).IsGreaterThan(0.0);
        await Assert.That(score.Violation!.Evidence!.OfType<EvidenceMarker>().Count()).IsEqualTo(2);
        await Assert.That(score.Violation!.Evidence!.OfType<EvidenceMeasure>().Any()).IsTrue();
    }

    [Test]
    public async Task A_soft_term_is_dormant_without_a_band()
    {
        // same crammed wools, but no envelopes → the term has no band to judge against → clean, not a violation.
        var score = new WoolWoolDistance().Measure(Ctx(CloseWoolsJson, SeedEnvelopes.Empty));
        await Assert.That(score.Violation).IsNull();
    }

    [Test]
    public async Task Wool_wool_distance_does_not_apply_to_a_single_wool()
    {
        var score = new WoolWoolDistance().Measure(Ctx("""
            {"plan":2,"globals":{"cell":5,"symmetry":"none"},
             "pieces":[{"id":"w1","role":"piece","rect":[0,0,2,2]}],
             "placements":{"wools":[{"piece":"w1","at":[5,5]}]}}
            """, SeedEnvelopes.Default));
        await Assert.That(new WoolWoolDistance().Value(Ctx("""
            {"plan":2,"globals":{"cell":5,"symmetry":"none"},
             "pieces":[{"id":"w1","role":"piece","rect":[0,0,2,2]}],
             "placements":{"wools":[{"piece":"w1","at":[5,5]}]}}
            """, SeedEnvelopes.Default))).IsNull();
        await Assert.That(score.Violation).IsNull();
    }

    // A seed defines the bands, so it lands in-band on every soft term by construction (the check guards term
    // bugs, not the seeds).
    [Test]
    [Arguments("two-teams-two-wools")]
    [Arguments("isolated-spawn")]
    [Arguments("rotate-wide-frontline")]
    public async Task A_seed_lands_in_band_on_every_soft_term(string seed)
    {
        var ctx = BoardTestSupport.SketchContext(BoardTestSupport.ReadFixture($"{seed}.plan.json"), SeedEnvelopes.Default);
        foreach (var term in LayoutEvaluator.AllTerms.OfType<SoftTerm>())
            await Assert.That(term.Measure(ctx).Violation).IsNull();
    }

    /// <summary><b>The dead share is ground no journey reaches, and a spur is what makes it move.</b> A board
    /// whose every piece is on somebody's way answers nothing; hang a spur off it that leads to no objective
    /// and the same board answers a share of itself. That is the measure the term scores — how much of a board
    /// the match actually spends, which is <c>G8</c>'s land-per-player read from the other side.</summary>
    [Test]
    public async Task The_dead_share_moves_when_a_spur_leads_nowhere()
    {
        // a lane with a spawn at one end and a wool at the other: every cell is on the one journey
        const string spent = """
            {"plan":2,"globals":{"cell":5,"symmetry":"none"},
             "pieces":[{"id":"lane","role":"piece","rect":[0,0,2,10]}],
             "placements":{"spawns":[{"piece":"lane","at":[5,2.5],"facing":"front"}],
                           "wools":[{"piece":"lane","at":[5,47.5]}]}}
            """;
        // the same board with a wide spur hanging off it, leading to nothing
        const string wasted = """
            {"plan":2,"globals":{"cell":5,"symmetry":"none"},
             "pieces":[{"id":"lane","role":"piece","rect":[0,0,2,10]},
                       {"id":"spur","role":"piece","rect":[2,2,8,6]}],
             "placements":{"spawns":[{"piece":"lane","at":[5,2.5],"facing":"front"}],
                           "wools":[{"piece":"lane","at":[5,47.5]}]}}
            """;
        var term = new DeadShare();

        var tight = term.Value(Ctx(spent, SeedEnvelopes.Empty));
        var loose = term.Value(Ctx(wasted, SeedEnvelopes.Empty));

        await Assert.That(tight).IsNotNull();
        await Assert.That(loose).IsNotNull();
        await Assert.That(loose!.Value).IsGreaterThan(tight!.Value)
            .Because("the spur is reachable ground on the way to nothing");
    }

    /// <summary>And a board with nowhere to go measures nothing: there is no journey for ground to be off,
    /// which is silence rather than a share of zero.</summary>
    [Test]
    public async Task A_board_with_no_objective_measures_no_dead_share()
    {
        const string aimless = """
            {"plan":2,"globals":{"cell":5,"symmetry":"none"},
             "pieces":[{"id":"lane","role":"piece","rect":[0,0,2,10]}]}
            """;

        await Assert.That(new DeadShare().Value(Ctx(aimless, SeedEnvelopes.Empty))).IsNull();
    }

    /// <summary>Two routes are needed before either can be laid over the other, so a board with no leg to
    /// read measures nothing here — silence, not a collision of zero.</summary>
    [Test]
    public async Task A_board_with_no_leg_measures_no_interference()
    {
        const string oneSided = """
            {"plan":2,"globals":{"cell":5,"symmetry":"none"},
             "pieces":[{"id":"lane","role":"piece","rect":[0,0,2,10]}],
             "placements":{"spawns":[{"piece":"lane","at":[5,2.5],"facing":"front"}],
                           "wools":[{"piece":"lane","at":[5,47.5]}]}}
            """;

        await Assert.That(new RouteInterference().Value(Ctx(oneSided, SeedEnvelopes.Empty))).IsNull();
    }

    // ── ThinMiddle (MD7) and LongMiddle (MD8) ───────────────────────────────────────────────────────────────

    // A rot_180 board whose zone joins the spawn's piece to its image, so the zone is the band between the fronts.
    private static string Band(int x, int z, int w, int h) => $$$"""
        {"plan":2,"globals":{"cell":4,"symmetry":"rot_180","maxPlayers":30},
         "pieces":[{"id":"p","role":"piece","rect":[{{{x}}},{{{z + h}}},{{{w}}},4]}],
         "zones":[{"id":"mid-band","rect":[{{{x}}},{{{z}}},{{{w}}},{{{h}}}]}],
         "placements":{"spawns":[{"piece":"p","at":[8,8],"facing":"front"}]}}
        """;

    [Test]
    public async Task A_band_thin_and_long_scores_each_shortfall_under_its_own_rule()
    {
        // milli: 16 blocks wide against the 40 floor is 24 short over half the floor (1.2), and 80 long is five
        // times its width against at most two (3)
        var thin = new ThinMiddle().Measure(Ctx(Band(-2, -10, 4, 20), SeedEnvelopes.Empty));
        var longScore = new LongMiddle().Measure(Ctx(Band(-2, -10, 4, 20), SeedEnvelopes.Empty));
        await Assert.That(thin.Distance).IsEqualTo(1.2).Within(1e-9);
        await Assert.That(thin.Violation!.RuleId).IsEqualTo("MD7");
        await Assert.That(longScore.Distance).IsEqualTo(3).Within(1e-9);
        await Assert.That(longScore.Violation!.RuleId).IsEqualTo("MD8");
    }

    [Test]
    public async Task A_band_wide_and_short_is_clean_and_a_plan_without_one_is_not_read()
    {
        await Assert.That(new ThinMiddle().Measure(Ctx(Band(-8, -4, 16, 8), SeedEnvelopes.Empty)).Distance).IsEqualTo(0);
        await Assert.That(new LongMiddle().Measure(Ctx(Band(-8, -4, 16, 8), SeedEnvelopes.Empty)).Distance).IsEqualTo(0);
        const string none = """
            {"plan":2,"globals":{"cell":4,"symmetry":"rot_180","maxPlayers":30},
             "pieces":[{"id":"p","role":"piece","rect":[0,20,4,4]}]}
            """;
        await Assert.That(new ThinMiddle().Measure(Ctx(none, SeedEnvelopes.Empty)).Distance).IsEqualTo(0);
        await Assert.That(new LongMiddle().Measure(Ctx(none, SeedEnvelopes.Empty)).Distance).IsEqualTo(0);
    }
}
