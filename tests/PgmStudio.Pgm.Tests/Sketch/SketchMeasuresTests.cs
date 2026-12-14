using System.Text.Json;
using PgmStudio.Pgm.Derive;
using PgmStudio.Pgm.Evaluate;
using PgmStudio.Pgm.Boards;
using PgmStudio.Pgm.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>
/// The evaluator's measures read off the ground a sketch builds — the board's structure and the walks between its
/// markers. A seed compiled to a layout and an intent and read back at the corpus's cell measures what the plan
/// measures, term by term, and a term the sketch asks never reaches for a plan it does not have.
/// </summary>
public sealed class SketchMeasuresTests
{
    private static (BoardModel Plan, string Layout, PgmStudio.Pgm.Authoring.MapIntent Intent) Compiled(string seed)
    {
        var plan = BoardModel.Parse(BoardTestSupport.ReadFixture(seed))!;
        var (layout, intent) = BoardCompiler.Compile(plan);
        return (plan, JsonSerializer.Serialize(layout, SketchLayout.Json), intent);
    }

    [Test]
    [Arguments("two-teams-one-wool.plan.json")]
    [Arguments("four-teams-quarter-turn.plan.json")]
    [Arguments("big-board-wool-two-sided-plaza-parallel-mid.plan.json")]
    [Arguments("four-team-wool-two-sided.plan.json")]
    [Arguments("irregular-board-1.plan.json")]
    [Arguments("irregular-board-2.plan.json")]
    public async Task A_compiled_seed_measures_on_its_sketch_what_its_plan_measures(string seed)
    {
        var (plan, layout, intent) = Compiled(seed);
        var planned = EvalContext.Build(plan, SeedEnvelopes.Default);
        var sketched = SketchMeasures.Context(layout, intent, SketchLayout.Parse(layout)?.Setup?.Board)!;

        foreach (var term in SketchMeasures.Terms.OfType<SoftTerm>())
            await Assert.That(term.Value(sketched)).IsEqualTo(term.Value(planned)).Because($"{term.RuleId} on {seed}");
    }

    [Test]
    public async Task A_floor_judges_on_its_sketch_what_it_judges_on_its_plan()
    {
        var fired = 0;
        foreach (var seed in Directory.GetFiles(BoardTestSupport.FixtureDir(), "*.plan.json").Select(Path.GetFileName).Order())
        {
            var (plan, layout, intent) = Compiled(seed!);
            var planned = EvalContext.Build(plan, SeedEnvelopes.Default);
            if (SketchMeasures.Context(layout, intent, SketchLayout.Parse(layout)?.Setup?.Board) is not { } sketched) continue;
            foreach (var term in SketchMeasures.Terms.Where(term => term.Kind == TermKind.Hard))
            {
                var (onSketch, onPlan) = (term.Measure(sketched).Violation, term.Measure(planned).Violation);
                await Assert.That(onSketch?.Finding.Measured).IsEqualTo(onPlan?.Finding.Measured).Because($"{term.Id} on {seed}");
                if (onPlan is not null) fired++;
            }
        }
        await Assert.That(fired).IsGreaterThan(0);
    }

    [Test]
    [Arguments("two-teams-one-wool.plan.json")]
    [Arguments("two-teams-two-wools.plan.json")]
    public async Task The_band_between_the_fronts_measures_as_the_plans_mid_band_does(string seed)
    {
        var (plan, layout, intent) = Compiled(seed);
        var planned = EvalContext.Build(plan, SeedEnvelopes.Default);
        var sketched = SketchMeasures.Context(layout, intent, SketchLayout.Parse(layout)?.Setup?.Board)!;

        foreach (var term in new ILayoutTerm[] { new PgmStudio.Pgm.Evaluate.Terms.ThinMiddle(), new PgmStudio.Pgm.Evaluate.Terms.LongMiddle() })
            await Assert.That(term.Measure(sketched).Distance).IsEqualTo(term.Measure(planned).Distance).Because($"{term.RuleId} on {seed}");
    }

    [Test]
    public async Task Every_hard_term_answers_a_board_read_off_no_plan()
    {
        foreach (var seed in Directory.GetFiles(BoardTestSupport.FixtureDir(), "*.plan.json").Select(Path.GetFileName).Order())
        {
            var (_, layout, intent) = Compiled(seed!);
            if (SketchMeasures.Context(layout, intent, SketchLayout.Parse(layout)?.Setup?.Board) is not { } sketched) continue;
            foreach (var term in LayoutEvaluator.AllTerms.Where(term => term.Kind == TermKind.Hard))
                await Assert.That(() => term.Measure(sketched)).ThrowsNothing().Because($"{term.Id} on {seed}");
        }
    }

    [Test]
    public async Task A_board_read_off_no_plan_refuses_a_term_that_asks_for_one()
    {
        var (_, layout, intent) = Compiled("two-teams-one-wool.plan.json");
        var context = SketchMeasures.Context(layout, intent, SketchLayout.Parse(layout)?.Setup?.Board)!;

        await Assert.That(() => context.Plan).Throws<InvalidOperationException>();
        await Assert.That(() => new PgmStudio.Pgm.Evaluate.Terms.MaxChainLength().Value(context)).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task A_measure_outside_its_band_is_a_complaint_carrying_its_number()
    {
        var (_, layout, intent) = Compiled("four-team-wool-two-sided.plan.json");

        foreach (var finding in SketchMeasures.Check(layout, intent))
        {
            await Assert.That(finding.Severity).IsEqualTo(Vocabulary.Severity.Complaint);
            await Assert.That(finding.Measured).IsNotNull();
        }
    }
}
