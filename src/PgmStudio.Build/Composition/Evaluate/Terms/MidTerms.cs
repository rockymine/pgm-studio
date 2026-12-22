using PgmStudio.Criteria;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;

namespace PgmStudio.Build.Composition.Evaluate.Terms;

/// <summary>CT4: contested mid islands — the neutral stepping stones a second team can also reach. Counted per
/// team (the fanned total over the orbit order) so a 2-team and a 4-team board are comparable. The specific
/// half of the retired island-count: a board scattered with more contested stones than the authored norm reads
/// over-fragmented.</summary>
public sealed class NeutralSteppingCount : SoftTerm
{
    public override string Id => "neutral-stepping-count";
    public override string RuleId => LayoutRules.SharedSteppingStones;
    public override Severity? Verdict => null;
    public override Limit Limit => Held(0, 4.5);

    public override double? Value(EvalContext ctx) =>
        ctx.Board.SteppingKind.Count(k => k == "neutral") / (double)ctx.Order;

    public override MeasureUnit Unit => MeasureUnit.Count;

    protected override string Reads(EvalContext ctx, string value) =>
        $"each team has {value} stepping stones that both teams can reach";
}

/// <summary>CT4: a team's own captive movement stones — the transient-link pads on its internal spawn↔wool route
/// that no enemy can flank (CT4's team transient-link, the WL4/SP6 bridge pads). Per team (fanned ÷ order).
/// Rare in the corpus, so the band is tight: a generator staking captive stones stands out.</summary>
public sealed class TeamSteppingCount : SoftTerm
{
    public override string Id => "team-stepping-count";
    public override string RuleId => LayoutRules.TeamSteppingStones;
    public override Severity? Verdict => null;
    public override Limit Limit => Held(0, 2);

    public override double? Value(EvalContext ctx) =>
        ctx.Board.SteppingKind.Count(k => k == "team") / (double)ctx.Order;

    public override MeasureUnit Unit => MeasureUnit.Count;

    protected override string Reads(EvalContext ctx, string value) =>
        $"each team has {value} stepping stones that only it can reach";
}

/// <summary>CT1: how many team↔team crossings the mid presents — the front-front build bands. One is the
/// channelled mid, two or more are parallel approaches, none is a hash (all flow directed through the mid
/// islands). A shared mid property, so the fanned count, not per-team — it tracks how many routes cross the
/// interface.</summary>
public sealed class BandCount : SoftTerm
{
    public override string Id => "band-count";
    public override string RuleId => LayoutRules.CrossingCount;
    public override Severity? Verdict => null;
    public override Limit Limit => Held(0, 3);

    public override double? Value(EvalContext ctx) => ctx.Board.Zones.Count(z => z.Kind == "front-front");

    public override MeasureUnit Unit => MeasureUnit.Count;

    protected override string Reads(EvalContext ctx, string value) =>
        $"the layout has {value} build regions that join two team sides";
}

/// <summary>CT5: how much a team cuts its own side — the intra/self isolation cuts (a piece severed from its
/// parent and bridged back across a slow-down gap: the isolated wool WL4, the isolated spawn SP6). Counted per
/// team (fanned ÷ order). A team side over- or under-cut relative to the authored norm reads wrong.</summary>
public sealed class IsolationCutCount : SoftTerm
{
    public override string Id => "isolation-cut-count";
    public override string RuleId => LayoutRules.TeamSideCuts;
    public override Severity? Verdict => null;
    public override Limit Limit => Held(0, 6);

    public override double? Value(EvalContext ctx) =>
        ctx.Board.Zones.Count(z => z.Kind is "intra" or "self") / (double)ctx.Order;

    public override MeasureUnit Unit => MeasureUnit.Count;

    protected override string Reads(EvalContext ctx, string value) =>
        $"each team side has {value} isolation cuts";
}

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
