using PgmStudio.Criteria;
using PgmStudio.Build.Composition.Evaluate;
using PgmStudio.Build.Composition.Evaluate.Terms;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Tests;
using PgmStudio.World;

namespace PgmStudio.Pgm.Tests.Evaluate;

/// <summary>
/// The soft "feel" terms and the limits they state. Each term scores distance outside its limit and draws its metric.
/// </summary>
public sealed class SoftTermsTests
{
    private static EvalContext Ctx(TestBoard board, int cell = 5) =>
        BoardTestSupport.SketchContext(board, cell);

    private static readonly Rectangle LaneRoom = new(0, 0, 10, 50);

    // A straight lane 10 blocks wide and 50 long, on a board with no symmetry.
    private static TestBoard Lane() => new TestBoard("none").Land(0, 0, 10, 50, 9);

    // two wools on one connected lane piece, ~15 blocks apart by surface path (cell 5) — below WL7's band low
    private static readonly TestBoard CloseWools = new TestBoard("none").Land(0, 0, 10, 30, 9)
        .Wool(new Rectangle(0, 0, 10, 30), new Pt(5, 9, 5), "red")
        .Wool(new Rectangle(0, 0, 10, 30), new Pt(5, 9, 20), "orange");

    /// <summary>A soft term's finding is one sentence: the thing it measured by kind and id, the value in the unit
    /// its rule states, and the edge of the band it broke, written as the rule writes it.</summary>
    [Test]
    public async Task A_soft_finding_names_what_it_measured_and_the_edge_it_broke()
    {
        var pair = new WoolWoolDistance().Measure(Ctx(CloseWools)).Violation!;

        await Assert.That(pair.Message).Matches(
            @"^wools '[\w-]+' and '[\w-]+' have a walking distance of \d+(\.\d)? blocks between them, less than \d+ blocks$");
    }

    [Test]
    public async Task Island_count_is_retired_from_the_catalogue()
    {
        await Assert.That(LayoutEvaluator.AllTerms.Any(t => t.Id == "island-count")).IsFalse();
    }

    [Test]
    public async Task Frontline_runs_read_isolated_spawn_straight_and_base_2island_offset()
    {
        // the derived frontline profile matches the authored examples: isolated-spawn's faces are flush-straight,
        // two-teams-one-wool's step (offset).
        var iso = BoardTestSupport.SketchFixture("isolated-spawn").Board.FrontlineRuns;
        await Assert.That(iso).IsNotEmpty();
        await Assert.That(iso.All(r => r.Profile == "straight")).IsTrue();

        var island = BoardTestSupport.SketchFixture("two-teams-one-wool").Board.FrontlineRuns;
        await Assert.That(island.Any(r => r.Profile == "offset")).IsTrue();
    }

    [Test]
    public async Task Spawn_wool_distance_fires_when_a_wool_hugs_the_spawn()
    {
        // spawn and wool on one lane piece, ~10 blocks apart by surface path — below WL2's band low.
        var score = new SpawnWoolDistance().Measure(Ctx(new TestBoard("none").Land(0, 0, 10, 20, 9)
            .Spawn(new Rectangle(0, 0, 10, 20), new Pt(5, 9, 0), 180, Side.North)
            .Wool(new Rectangle(0, 0, 10, 20), new Pt(5, 9, 10))));
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Violation!.RuleId).IsEqualTo("WL13");
        await Assert.That(score.Violation!.Evidence!.OfType<EvidenceMeasure>().Any()).IsTrue();
    }

    [Test]
    public async Task Wool_wool_distance_fires_on_crammed_wools_and_draws_the_pair()
    {
        var score = new WoolWoolDistance().Measure(Ctx(CloseWools));
        await Assert.That(score.Violation).IsNotNull();
        await Assert.That(score.Distance).IsGreaterThan(0.0);
        await Assert.That(score.Violation!.Evidence!.OfType<EvidenceMarker>().Count()).IsEqualTo(2);
        await Assert.That(score.Violation!.Evidence!.OfType<EvidenceMeasure>().Any()).IsTrue();
    }

    [Test]
    public async Task Wool_wool_distance_does_not_apply_to_a_single_wool()
    {
        var score = new WoolWoolDistance().Measure(Ctx(new TestBoard("none").Land(0, 0, 10, 10, 9).Wool(new Rectangle(0, 0, 10, 10), new Pt(5, 9, 5))));
        await Assert.That(new WoolWoolDistance().Value(Ctx(new TestBoard("none").Land(0, 0, 10, 10, 9).Wool(new Rectangle(0, 0, 10, 10), new Pt(5, 9, 5))))).IsNull();
        await Assert.That(score.Violation).IsNull();
    }

    // A seed defines the bands, so it lands in-band on every soft term by construction (the check guards term
    // bugs, not the seeds).
    [Test]
    [Arguments("four-team-wool-two-sided")]
    [Arguments("isolated-spawn")]
    [Arguments("rotate-wide-frontline")]
    public async Task A_seed_lands_in_band_on_every_soft_term(string seed)
    {
        var ctx = BoardTestSupport.SketchFixture(seed);
        foreach (var term in LayoutEvaluator.AllTerms.OfType<SoftTerm>())
            await Assert.That(term.Measure(ctx).Violation).IsNull();
    }
}
