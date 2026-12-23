using PgmStudio.Criteria;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Evaluate;

/// <summary>A criterion on the board's regions as a term, scored by the judgement farthest outside its limit.</summary>
/// <param name="criterion">The criterion judged, which cites an older rule.</param>
public sealed class CriterionTerm(Criterion criterion) : ILayoutTerm
{
    /// <summary>One term for each criterion on the board's regions.</summary>
    public static readonly IReadOnlyList<ILayoutTerm> All = [.. LayoutCriteria.All.Select(criterion => new CriterionTerm(criterion))];

    private static readonly IReadOnlyList<Criterion> Gating =
        [LayoutCriteria.LandMeetsByEdge, LayoutCriteria.VoidHop, LayoutCriteria.CorridorWidth, LayoutCriteria.SpawnFromCrossing, LayoutCriteria.WoolOffCrossing];

    public string Id => criterion.Name;
    public string RuleId => criterion.Alias!;
    public TermKind Kind => Gating.Contains(criterion) ? TermKind.Hard : TermKind.Soft;
    public Limit? Limit => criterion.Limits[0];
    public Severity? Verdict => criterion.Verdict;

    public TermScore Measure(EvalContext ctx)
    {
        var worst = CriteriaCatalogue.Judge(ctx.Space, criterion).Where(judgement => !judgement.Met)
            .Select(judgement => (Judgement: judgement, Distance: criterion.Limits[0].Outside(judgement.Measured!.Value)))
            .OrderByDescending(judged => judged.Distance).FirstOrDefault();
        return worst.Judgement is not { } judgement ? TermScores.Clean(this)
            : new TermScore(Id, Kind, worst.Distance, new Violation(Id, judgement.Raised()));
    }
}
