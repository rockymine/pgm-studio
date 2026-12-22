using PgmStudio.Criteria;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;

namespace PgmStudio.Build.Composition.Evaluate.Terms;

/// <summary>CT9: a split frontline encloses a contested middle void in the tip-gap, and that void must carry a
/// rotation link — a bridge, a band, or a stepping stone across it — so players can rotate between the two lanes
/// instead of committing to one side. A middle void the deriver leaves with <b>no</b> crossing route (no
/// front-front / neutral-neutral zone ringing it) is the rotation failure: the long dead void where the teams
/// never meet. No authored map carries one (the band is [0,0]); any is a hard feel defect. Counts them.</summary>
public sealed class UncrossedMiddleVoid : SoftTerm
{
    public override string Id => "uncrossed-middle-void";
    public override string RuleId => LayoutRules.UncrossedMiddleHole;
    public override Limit Limit => Held(0, 0);

    public override double? Value(EvalContext ctx) =>
        ctx.Board.Voids.Count(v => v.Class == "middle" && v.CrossRoutes == 0);

    public override MeasureUnit Unit => MeasureUnit.Count;

    protected override string Reads(EvalContext ctx, string value) =>
        $"the layout has {value} holes in the mid that no build region crosses";
}
