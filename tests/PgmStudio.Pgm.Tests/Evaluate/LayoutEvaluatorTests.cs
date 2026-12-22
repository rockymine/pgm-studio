using PgmStudio.Build.Composition;
using PgmStudio.Build.Composition.Evaluate;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Tests.Compose;
using PgmStudio.Tests;

namespace PgmStudio.Pgm.Tests.Evaluate;

/// <summary>
/// The evaluator engine: hard penalties dominate the score, the gate short-circuits on the first hard
/// violation, and the profile is the on/off switch. The load-bearing regression: every plan the composer emits
/// passes the gate and scores 0 (the dissolved <c>Composer.Acceptable</c> and the evaluator agree exactly).
/// </summary>
public sealed class LayoutEvaluatorTests
{
    // A wool and no spawn: the board structural integrity refuses.
    private static PgmStudio.Build.Composition.Evaluate.EvalContext ErrorBoard() => BoardTestSupport.SketchContext(
        new TestBoard("none").Land(0, 0, 2, 2, 9).Wool(new Rectangle(0, 0, 2, 2), new Pt(5, 9, 5)), cell: 1);

    [Test]
    public async Task A_clean_composed_plan_is_valid_with_no_hard_violation()
    {
        // Composed plans pass the gate (no hard violation); their soft score is how authored-like they are —
        // nonzero is expected once soft terms score against the seed envelopes.
        var plan = ComposedBoards.Of(new ComposeRequest(12, seed: 1));
        var eval = LayoutEvaluator.Evaluate(BoardTestSupport.SketchContext(plan), EvaluationProfile.Default);
        await Assert.That(eval.IsValid).IsTrue();
        await Assert.That(eval.Violations.Any(v => v.RuleId == "STRUCT")).IsFalse();
    }

    [Test]
    public async Task A_hard_violation_dominates_the_score_and_invalidates()
    {
        var eval = LayoutEvaluator.Evaluate(ErrorBoard(), EvaluationProfile.Default);
        await Assert.That(eval.IsValid).IsFalse();
        await Assert.That(eval.Score).IsGreaterThanOrEqualTo(LayoutEvaluator.HardPenalty);
        await Assert.That(eval.Violations.Any(v => v.RuleId == "STRUCT")).IsTrue();
    }

    [Test]
    public async Task The_gate_returns_the_first_hard_violation()
    {
        var violation = LayoutEvaluator.Gate(ErrorBoard(), EvaluationProfile.Default);
        await Assert.That(violation).IsNotNull();
        await Assert.That(violation!.RuleId).IsEqualTo("STRUCT");
    }

    [Test]
    public async Task Disabling_a_term_in_the_profile_skips_it()
    {
        var ctx = ErrorBoard();
        var profile = EvaluationProfile.Default.With("structural-integrity", enabled: false);
        await Assert.That(LayoutEvaluator.Gate(ctx, profile)).IsNull();
    }

    // Every plan the composer emits must pass the gate (no hard violation) — the permanent form of the
    // byte-identity check made when Composer.Acceptable was dissolved into the evaluator. (Soft score is not
    // asserted 0: soft terms measure authored-likeness, which the composer does not yet optimize.)
    [Test]
    public async Task Every_composed_plan_passes_the_hard_gate()
    {
        foreach (var players in new[] { 12, 20 })
            for (ulong seed = 1; seed <= 10; seed++)
            {
                var plan = ComposedBoards.Of(new ComposeRequest(players, seed: seed));
                var ctx = BoardTestSupport.SketchContext(plan);
                await Assert.That(LayoutEvaluator.Gate(ctx, EvaluationProfile.Default)).IsNull();
                await Assert.That(LayoutEvaluator.Evaluate(BoardTestSupport.SketchContext(plan), EvaluationProfile.Default).IsValid).IsTrue();
            }
    }

    // The reject sink is opt-in: passing one never changes the composed plan, and every captured record cites a
    // real gate rule with a reproducible seed/attempt.
    [Test]
    public async Task The_reject_sink_captures_well_formed_records_without_changing_output()
    {
        var knownRules = LayoutEvaluator.AllTerms.Select(t => t.RuleId).ToHashSet();
        var sink = new CollectingSink();
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var withoutSink = ComposerFingerprint.SketchText(ComposedBoards.Of(new ComposeRequest(20, seed: seed)));
            var withSink = ComposerFingerprint.SketchText(Composer.ComposeStages(new ComposeRequest(20, seed: seed), sink));
            await Assert.That(withSink).IsEqualTo(withoutSink);
        }
        foreach (var r in sink.Records)
        {
            // two stages reject: the spend gate, which cites G8 because the budget is what it holds the unit
            // to, and the acceptance gate, which cites the term that fired
            await Assert.That(new[] { "spend", "acceptance" }).Contains(r.Stage);
            if (r.Stage == "acceptance") await Assert.That(knownRules).Contains(r.RuleId);
            else await Assert.That(r.RuleId).IsEqualTo("G8");
        }
    }

    private sealed class CollectingSink : IComposeRejectSink
    {
        public List<RejectRecord> Records { get; } = [];
        public void Reject(RejectRecord record) => Records.Add(record);
    }
}
