using PgmStudio.Criteria;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;

namespace PgmStudio.Build.Composition.Evaluate.Terms;

/// <summary>WL9: a team's wools sit <b>comparably far from the spawn</b>. The metric is the spread (max −
/// min) of the per-wool spawn→wool walk distances, in blocks — the same measure as
/// <see cref="SpawnWoolDistance"/>. A large spread means one wool is trivially defended (spawn on its
/// doorstep) while another is left to fend for itself. Applies only with two or more reachable wools.</summary>
public sealed class SpawnWoolSpread : SoftTerm
{
    public override string Id => "spawn-wool-spread";
    public override string RuleId => LayoutRules.WoolSpawnSpread;
    public override Limit Limit => Held(0, 73);

    public override double? Value(EvalContext ctx)
    {
        var d = Triangle.SpawnDistances(ctx).Where(v => v is not null).Select(v => v!.Value).ToList();
        return d.Count < 2 ? null : d.Max() - d.Min();
    }

    public override MeasureUnit Unit => MeasureUnit.Blocks;

    protected override string Reads(EvalContext ctx, string value)
    {
        var (near, far) = Triangle.Extremes(ctx, Triangle.SpawnDistances(ctx));
        return $"wool '{far}' has a walking distance from the spawn {value} longer than wool '{near}'";
    }

    protected override IReadOnlyList<string> Subjects(EvalContext ctx) =>
        ctx.Walks.Spawns.Select(s => s.Owner).Concat(ctx.Walks.Wools.Select(w => w.Owner)).Distinct().ToList();
}

/// <summary>WL10 (distance half): how far the <b>most exposed wool</b> sits from the frontline edge — the
/// seam where the mid build band meets the land, the line an attacker crosses onto the team side. Measured
/// as the smallest per-wool surface traversal to a band cell, in blocks. Dormant when the plan carries no
/// mid band.</summary>
public sealed class WoolFrontDistance : SoftTerm
{
    public override string Id => "wool-front-distance";
    public override string RuleId => LayoutRules.WoolFrontDistance;
    public override Limit Limit => Held(22, 147);

    public override double? Value(EvalContext ctx)
    {
        var d = Triangle.FrontDistances(ctx).Where(v => v is not null).Select(v => v!.Value).ToList();
        return d.Count == 0 ? null : d.Min();
    }

    public override MeasureUnit Unit => MeasureUnit.Blocks;

    protected override string Reads(EvalContext ctx, string value) =>
        $"wool '{Triangle.Extremes(ctx, Triangle.FrontDistances(ctx)).Near}' has a walking distance of {value} to where its team's ground meets the build region";

    protected override IReadOnlyList<string> Subjects(EvalContext ctx) =>
        ctx.Walks.Wools.Select(w => w.Owner).ToList();
}

/// <summary>WL10 (triangle half): the spawn–wool–frontline <b>triangle stays balanced across a team's
/// wools</b>. Per wool, the <i>defence deficit</i> is its spawn distance minus its frontline distance —
/// roughly how much farther the defender travels than the attacker. The metric is the spread (max − min) of
/// the deficits, in blocks: a front-near wool with a far spawn (free to capture) beside a back wool with the
/// spawn on its doorstep (trivially defended) reads as a large spread. Applies only with two or more wools
/// carrying both distances.</summary>
public sealed class WoolFrontBalance : SoftTerm
{
    public override string Id => "wool-front-balance";
    public override string RuleId => LayoutRules.WoolFrontBalance;
    public override Limit Limit => Held(0, 116);

    public override double? Value(EvalContext ctx)
    {
        var spawn = Triangle.SpawnDistances(ctx);
        var front = Triangle.FrontDistances(ctx);
        var deficits = spawn.Zip(front, (s, f) => s is not null && f is not null ? s.Value - f.Value : (double?)null)
            .Where(v => v is not null).Select(v => v!.Value).ToList();
        return deficits.Count < 2 ? null : deficits.Max() - deficits.Min();
    }

    public override MeasureUnit Unit => MeasureUnit.Blocks;

    protected override string Reads(EvalContext ctx, string value)
    {
        var spawn = Triangle.SpawnDistances(ctx);
        var front = Triangle.FrontDistances(ctx);
        var (low, high) = Triangle.Extremes(ctx, [.. spawn.Zip(front, (s, f) => s is not null && f is not null ? s.Value - f.Value : (double?)null)]);
        return $"wools '{high}' and '{low}' differ by {value} in walking distance from the spawn less walking distance to where its team's ground meets the build region";
    }

    protected override IReadOnlyList<string> Subjects(EvalContext ctx) =>
        ctx.Walks.Spawns.Select(s => s.Owner).Concat(ctx.Walks.Wools.Select(w => w.Owner)).Distinct().ToList();
}

/// <summary>The longest walk from a spawn to a wool over the shortest one, on a board with two or more wools.</summary>
public sealed class SpawnWoolRatio : SoftTerm
{
    public override string Id => "spawn-wool-ratio";
    public override string RuleId => LayoutRules.WoolSpawnRatio;
    public override Limit Limit => Held(1, 1.220339);

    public override double? Value(EvalContext ctx)
    {
        var d = Triangle.SpawnDistances(ctx).Where(v => v is not null).Select(v => v!.Value).ToList();
        return d.Count < 2 || d.Min() <= 0 ? null : d.Max() / d.Min();
    }

    public override MeasureUnit Unit => MeasureUnit.Times;

    protected override string Reads(EvalContext ctx, string value)
    {
        var (near, far) = Triangle.Extremes(ctx, Triangle.SpawnDistances(ctx));
        return $"wool '{far}' has {value} the walking distance from the spawn that wool '{near}' has";
    }

    protected override IReadOnlyList<string> Subjects(EvalContext ctx) =>
        ctx.Walks.Spawns.Select(s => s.Owner).Concat(ctx.Walks.Wools.Select(w => w.Owner)).Distinct().ToList();
}

/// <summary>The longest walk from a wool to the frontline over the shortest one, on a board with two or more wools.</summary>
public sealed class WoolFrontRatio : SoftTerm
{
    public override string Id => "wool-front-ratio";
    public override string RuleId => LayoutRules.WoolFrontRatio;
    public override Limit Limit => Held(1, 1.439025);

    public override double? Value(EvalContext ctx)
    {
        var d = Triangle.FrontDistances(ctx).Where(v => v is not null).Select(v => v!.Value).ToList();
        return d.Count < 2 || d.Min() <= 0 ? null : d.Max() / d.Min();
    }

    public override MeasureUnit Unit => MeasureUnit.Times;

    protected override string Reads(EvalContext ctx, string value)
    {
        var (near, far) = Triangle.Extremes(ctx, Triangle.FrontDistances(ctx));
        return $"wool '{far}' has {value} the walking distance to where its team's ground meets the build region that wool '{near}' has";
    }

    protected override IReadOnlyList<string> Subjects(EvalContext ctx) =>
        ctx.Walks.Wools.Select(w => w.Owner).ToList();
}

/// <summary>The walk from the wool farthest from the frontline to it.</summary>
public sealed class WoolFrontRemoteness : SoftTerm
{
    public override string Id => "wool-front-remoteness";
    public override string RuleId => LayoutRules.WoolRemoteness;
    public override Limit Limit => Held(25, 130);

    public override double? Value(EvalContext ctx)
    {
        var d = Triangle.FrontDistances(ctx).Where(v => v is not null).Select(v => v!.Value).ToList();
        return d.Count == 0 ? null : d.Max();
    }

    public override MeasureUnit Unit => MeasureUnit.Blocks;

    protected override string Reads(EvalContext ctx, string value) =>
        $"wool '{Triangle.Extremes(ctx, Triangle.FrontDistances(ctx)).Far}' has a walking distance of {value} to where its team's ground meets the build region";

    protected override IReadOnlyList<string> Subjects(EvalContext ctx) =>
        ctx.Walks.Wools.Select(w => w.Owner).ToList();
}

/// <summary>The shared per-wool distance reads of the spawn–wool–frontline triangle, all by <see cref="Walk"/>
/// over the walkable set (pieces + zones) in blocks, index-aligned with
/// <c>Walks.Wools</c> (<c>null</c> where a wool is unreachable or the target is absent).</summary>
internal static class Triangle
{
    /// <summary>The ids of the wools a per-wool list holds its smallest and its largest value for, the list
    /// being in the plan's wool order.</summary>
    public static (string Near, string Far) Extremes(EvalContext ctx, List<double?> perWool)
    {
        var known = perWool.Select((value, index) => (value, index)).Where(entry => entry.value is not null).ToList();
        if (known.Count == 0) return ("", "");
        var wools = ctx.Walks.Wools;
        return (wools[known.MinBy(entry => entry.value).index].Id, wools[known.MaxBy(entry => entry.value).index].Id);
    }

    /// <summary>Per wool: the traversal distance from the nearest spawn, in blocks.</summary>
    public static List<double?> SpawnDistances(EvalContext ctx)
    {
        var ground = ctx.Walks.Ground;
        var spawns = ctx.Walks.Spawns.Where(s => s.Cell is not null).Select(s => s.Cell!.Value).ToList();
        return ctx.Walks.Wools.Select(w =>
        {
            if (spawns.Count == 0 || w.Cell is not { } wc)
                return (double?)null;
            if (ground.Stand(wc) is not { } target) return null;
            double? best = null;
            foreach (var seat in spawns)
                if (ground.Stand(seat) is { } from && Walk.Between(from, target, ground) is { } walked
                    && walked.Cost.Distance < (best ?? double.MaxValue))
                    best = walked.Cost.Distance;
            return best;
        }).ToList();
    }

    /// <summary>Per wool: the traversal distance to the nearest <b>front-front build cell</b> — the mid band
    /// as the derived board reads it (the build region linking the two team fronts, whatever its plan zone is
    /// named), the seam an attacker crosses — in blocks. Null where the board carries no such band or the wool
    /// cannot reach it.</summary>
    public static List<double?> FrontDistances(EvalContext ctx)
    {
        var ground = ctx.Walks.Ground;
        var band = FrontBand(ctx);
        return ctx.Walks.Wools.Select(w => w.Cell is { } cell ? ToBand(ground, band, cell) : null).ToList();
    }

    /// <summary>Per spawn: the same traversal from the spawn marker to the nearest front-front build cell —
    /// how far a player who has just spawned walks before the crossing, in blocks.</summary>
    public static List<double?> SpawnFrontDistances(EvalContext ctx)
    {
        var ground = ctx.Walks.Ground;
        var band = FrontBand(ctx);
        return ctx.Walks.Spawns.Select(s => s.Cell is { } cell ? ToBand(ground, band, cell) : null).ToList();
    }

    private static HashSet<(int X, int Z)> FrontBand(EvalContext ctx) =>
        ctx.Board.BuildKindOf.Where(kv => kv.Value == "front-front").Select(kv => kv.Key).ToHashSet();

    private static double? ToBand(WalkGround ground, HashSet<(int X, int Z)> band, (int X, int Z) cell)
    {
        if (band.Count == 0 || ground.Stand(cell) is not { } from) return null;
        // One field out of the marker prices every band cell at once, rather than a walk apiece.
        double? best = null;
        foreach (var (place, cost) in Walk.Field(from, ground))
            if (band.Contains(place.Cell) && cost.Distance < (best ?? double.MaxValue))
                best = cost.Distance;
        return best;
    }
}
