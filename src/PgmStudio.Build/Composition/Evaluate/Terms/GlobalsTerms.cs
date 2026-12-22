using PgmStudio.Criteria;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Evaluate.Terms;

/// <summary>G5: every void gap a build area bridges between two landmasses is a 10..20-block hop, measured
/// between their nearest columns. Reads the hop the sketch's board check measures.</summary>
public sealed class GapHopBand : ILayoutTerm
{
    public const int MinHop = 10;
    public const int MaxHop = 20;

    public string Id => "gap-hop-band";
    public string RuleId => LayoutRules.VoidHop;
    public TermKind Kind => TermKind.Hard;

    public TermScore Measure(EvalContext ctx) => TermScores.Raised(this, ctx);
}

/// <summary>The share of a board's ground on no way between two of its places; null where the board states no objective.</summary>
public sealed class DeadShare : SoftTerm
{
    public override string Id => "dead-share";
    public override string RuleId => LayoutRules.GroundOffRoutes;
    public override Limit Limit => Held(0, 0.120438);

    public override double? Value(EvalContext ctx) =>
        ctx.Flow.Gamemode == "none" || ctx.Flow.GroundBlocks == 0 ? null : ctx.Flow.DeadShare;

    public override MeasureUnit Unit => MeasureUnit.Percent;

    protected override string Reads(EvalContext ctx, string value) =>
        $"the layout has {value} of its ground off every route between waypoints";
}

/// <summary>How much of the ground a defence crosses to reach an objective is ground the attack is already
/// on — the share of the defender's corridor the attacker's corridor also covers, averaged over the board's
/// objectives. Both ribbons are walked over the ground their own side has, at the detour tolerance the
/// coverage read uses, from each side's own spawn.
///
/// <para><c>CT8</c> claims a hole gives alternative routes between lanes; counting those routes does not say
/// whether taking one buys anything, and this does. A board whose ways in all collide with the reinforcement
/// lane offers no approach that misses it, whatever its route count reads; a board where the share falls is
/// one on which going round is worth its distance. A global scalar, so there is no single rectangle to point
/// at — <c>CellFlow</c>'s own read gives it per objective, which is what an author acts on.</para>
///
/// <para>Null where the plan states no leg to read: both spawns and an enemy wool are needed before two
/// routes can be laid over each other, and a board with one route has no collision rather than a collision
/// of zero.</para></summary>
public sealed class RouteInterference : SoftTerm
{
    public override string Id => "route-interference";
    public override string RuleId => LayoutRules.SharedAttackRoute;
    public override Limit Limit => Held(0, 0.875);

    public override double? Value(EvalContext ctx) =>
        ctx.Flow.Legs.Count == 0 ? null : ctx.Flow.Interference;

    public override MeasureUnit Unit => MeasureUnit.Percent;

    protected override string Reads(EvalContext ctx, string value) =>
        $"the layout's attacking route covers {value} of its defending route, averaged over the objectives";
}
