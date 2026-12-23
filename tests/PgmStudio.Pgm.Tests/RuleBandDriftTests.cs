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
    /// <summary>How each banded term's rule states its band: between both ends, or the most or the least
    /// alone where the other end cannot be broken (a count from zero, a ratio from its ideal of one). The unit and the
    /// rounding are the term's own, written by <see cref="Measures"/>.</summary>
    private static readonly (string Term, string Rule, string Ends)[] Stated =
    [
        ("crossingCount", "CT1", "most"),
        ("sharedSteppingStones", "CT4", "most"),
        ("teamSteppingStones", "CT13", "most"),
        ("teamSideCuts", "CT5", "most"),
        ("holeCount", "CT8", "most"),
        ("sharedAttackWay", "CT14", "most"),
        ("frontLineCount", "FR4", "most"),
        ("frontLineWidth", "FR6", "most"),
        ("groundOffWays", "LN5", "most"),
        ("laneWidth", "LN1", "between"),
        ("laneLength", "LN2", "between"),
        ("wool-wool-distance", "WL7", "between"),
        ("spawn-wool-distance", "WL13", "between"),
        ("woolSpawnSpread", "WL9", "most"),
        ("woolSpawnRatio", "WL15", "most times"),
        ("woolFromCrossing", "WL10", "between"),
        ("spawnFromCrossing", "SP10", "least"),
        ("woolOffCrossing", "WL19", "least"),
        ("woolFrontBalance", "WL16", "most"),
        ("woolCrossingRatio", "WL17", "most times"),
        ("farthestWoolFromCrossing", "WL18", "between"),
        ("frontLineNarrow", "FR9", "least"),
        ("holeWidth", "LN6", "least"),
        ("teamGapWidth", "CT12", "between"),
        ("voidHop", "G5", "between"),
        ("corridorWidth", "G2", "least"),
        ("approachWallMouth", "ST8", "between"),
        ("goal-spawn-ratio", "GO1", "between"),
        ("own-goal-distance", "GO2", "between"),
        ("opposing-goal-distance", "GO3", "between"),
        ("goal-spawn-distance", "GO4", "between"),
    ];

    // Their rules say the limit in a sentence of their own: a half, a third, as wide as it needs to be, never at a corner alone.
    private static readonly string[] Unstated = ["landMeetsByEdge", "middleZoneWidth", "middleZoneLength", "frontLineShare"];

    [Test]
    public async Task Every_banded_term_is_stated()
    {
        var banded = LayoutEvaluator.AllTerms.Where(term => term is SoftTerm || (term.Limit is not null && !Unstated.Contains(term.Id)))
            .Select(term => term.Id);

        await Assert.That(banded.Except(Stated.Select(row => row.Term))).IsEmpty();
    }

    [Test]
    public async Task Every_rule_states_the_band_its_term_scores_against()
    {
        var means = RuleCatalog.Read([typeof(LayoutRules).Assembly]).ToDictionary(rule => rule.Rule, rule => rule.Means);
        var terms = LayoutEvaluator.AllTerms.ToDictionary(term => term.Id);
        var drifted = new List<string>();

        foreach (var (termId, rule, ends) in Stated)
        {
            var term = terms[termId];
            var unit = term is SoftTerm soft ? soft.Unit : ends == "most times" ? MeasureUnit.Times
                : term.Limit!.Unit is MeasureUnit.Blocks or MeasureUnit.Share ? term.Limit.Unit : MeasureUnit.Count;
            var expected = ends == "between"
                ? PgmStudio.Build.Composition.Evaluate.Measures.Between(term.Limit!.Low!.Value, term.Limit.High!.Value, unit)
                : ends == "least" ? $"less than {PgmStudio.Build.Composition.Evaluate.Measures.Bound(term.Limit!.Low!.Value, unit)}"
                : $"more than {PgmStudio.Build.Composition.Evaluate.Measures.Bound(term.Limit!.High!.Value, unit)}";
            if (term.RuleId != rule || !means[rule].Contains(expected, StringComparison.Ordinal))
                drifted.Add($"{rule} ({termId}) should say \"{expected}\": {means[rule]}");
        }

        await Assert.That(drifted).IsEmpty();
    }
}
