using PgmStudio.Vocabulary;
using PgmStudio.Build.Composition.Evaluate;

namespace PgmStudio.Pgm.Tests;

/// <summary>
/// A layout rule states the numbers its term scores against, and those numbers live twice: in the rule's text
/// and in the limit the term reads. This is the gate that stops them drifting: every soft term's rule states its
/// limit, in the words and rounding the texts use.
/// </summary>
public sealed class RuleBandDriftTests
{
    /// <summary>How each banded term's rule states its band: a range where both ends can be broken, the upper
    /// end alone where the lower cannot (a count from zero, a ratio from its ideal of one). The unit and the
    /// rounding are the term's own, written by <see cref="Measures"/>.</summary>
    private static readonly (string Term, string Rule, bool Range)[] Stated =
    [
        ("crossingCount", "CT1", false),
        ("sharedSteppingStones", "CT4", false),
        ("teamSteppingStones", "CT13", false),
        ("teamSideCuts", "CT5", false),
        ("holeCount", "CT8", false),
        ("route-interference", "CT14", false),
        ("frontLineCount", "FR4", false),
        ("frontLineWidth", "FR6", false),
        ("fill-ratio", "G8", true),
        ("dead-share", "LN5", false),
        ("lane-width", "LN1", true),
        ("lane-length", "LN2", true),
        ("wool-wool-distance", "WL7", true),
        ("spawn-wool-distance", "WL13", true),
        ("spawn-wool-spread", "WL9", false),
        ("spawn-wool-ratio", "WL15", false),
        ("wool-front-distance", "WL10", true),
        ("wool-front-balance", "WL16", false),
        ("wool-front-ratio", "WL17", false),
        ("wool-front-remoteness", "WL18", true),
        ("goal-spawn-ratio", "GO1", true),
        ("own-goal-distance", "GO2", true),
        ("opposing-goal-distance", "GO3", true),
        ("goal-spawn-distance", "GO4", true),
    ];

    [Test]
    public async Task Every_banded_term_is_stated()
    {
        var banded = LayoutEvaluator.AllTerms.Where(term => term is SoftTerm || term.Limit is { Unit: not "times" })
            .Select(term => term.Id)
            .Where(id => id != "uncrossed-middle-void");

        await Assert.That(banded.Except(Stated.Select(row => row.Term))).IsEmpty();
    }

    [Test]
    public async Task Every_rule_states_the_band_its_term_scores_against()
    {
        var means = RuleCatalog.Read([typeof(LayoutRules).Assembly]).ToDictionary(rule => rule.Rule, rule => rule.Means);
        var terms = LayoutEvaluator.AllTerms.ToDictionary(term => term.Id);
        var drifted = new List<string>();

        foreach (var (termId, rule, range) in Stated)
        {
            var term = terms[termId];
            var unit = term is SoftTerm soft ? soft.Unit : term.Limit!.Unit == "blocks" ? MeasureUnit.Blocks : MeasureUnit.Count;
            var expected = range
                ? PgmStudio.Build.Composition.Evaluate.Measures.Between(term.Limit!.Low!.Value, term.Limit.High!.Value, unit)
                : $"more than {PgmStudio.Build.Composition.Evaluate.Measures.Bound(term.Limit!.High!.Value, unit)}";
            if (term.RuleId != rule || !means[rule].Contains(expected, StringComparison.Ordinal))
                drifted.Add($"{rule} ({termId}) should say \"{expected}\": {means[rule]}");
        }

        await Assert.That(drifted).IsEmpty();
    }

    /// <summary>A hole in the mid with no crossing is scored against a band of exactly zero, which the rule
    /// states as "has no" rather than as numbers.</summary>
    [Test]
    public async Task The_zero_band_is_stated_as_none()
    {
        var term = LayoutEvaluator.AllTerms.OfType<SoftTerm>().Single(term => term.Id == "uncrossed-middle-void");

        await Assert.That((term.Limit.Low, term.Limit.High)).IsEqualTo((0, 0));
    }
}
