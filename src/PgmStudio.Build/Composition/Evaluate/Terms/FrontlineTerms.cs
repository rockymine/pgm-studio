using PgmStudio.Criteria;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;

namespace PgmStudio.Build.Composition.Evaluate.Terms;

/// <summary>FR4: a team's angles of attack — the number of distinct void-facing frontline faces it presents, per
/// team (fanned runs ÷ orbit order). A team side fragmented into many exposed faces reads over-exposed; the
/// corpus keeps it low. (FR4's "a single face is fine when it is wide" is the count↔width coupling the composite
/// scores later — this term is the count alone.) Reads the derived frontline runs — no shape names.</summary>
public sealed class FrontlineCount : SoftTerm
{
    public override string Id => "frontline-count";
    public override string RuleId => LayoutRules.FrontlineFaceCount;
    public override Severity? Verdict => null;
    public override Limit Limit => Held(1, 8);

    public override double? Value(EvalContext ctx)
    {
        var runs = ctx.Board.FrontlineRuns;
        if (runs.Count == 0) return null;
        return runs.Count / (double)ctx.Order;
    }

    public override MeasureUnit Unit => MeasureUnit.Count;

    protected override string Reads(EvalContext ctx, string value) =>
        $"each team has {value} front lines";
}

/// <summary>FR6: the width of a team's broadest frontline face, in blocks — the wide-vs-split axis. A wide front
/// is one face of 30 to 40 blocks; a split front is narrower tips hung off a hub. Bands how broad the widest authored face
/// runs; a frontline far wider than the corpus over-commits the edge. Reads the widest derived frontline run.
///
/// <para><b>A destroy board has no width to bound</b> (FR6, author): a board played for cores or destroyables
/// may carry a front as broad as the ground it docks — what bounds it there is that the zone abuts its pieces
/// and does not overhang them (`BZ9`), which is geometry rather than a number. Answering null leaves such a
/// board out of the scoring and out of the band alike, so the number stays the wool board's own.</para></summary>
public sealed class FrontlineWidth : SoftTerm
{
    public override string Id => "frontline-width";
    public override string RuleId => LayoutRules.FrontlineFaceWidth;
    public override Limit Limit => Held(5, 80);

    public override double? Value(EvalContext ctx)
    {
        var goals = ctx.Goals;
        if (goals.Wools == 0 && (goals.Destroyables > 0 || goals.Cores > 0)) return null;

        var runs = ctx.Board.FrontlineRuns;
        if (runs.Count == 0) return null;
        return runs.Max(r => r.Width) * ctx.Nav.Cell;
    }

    public override MeasureUnit Unit => MeasureUnit.Blocks;

    protected override string Reads(EvalContext ctx, string value)
    {
        var run = ctx.Board.FrontlineRuns.MaxBy(r => r.Width);
        var cell = ctx.Nav.Cell;
        return $"the front line from ({run.X1 * cell}, {run.Z1 * cell}) to ({run.X2 * cell}, {run.Z2 * cell}) is {value} wide";
    }
}
