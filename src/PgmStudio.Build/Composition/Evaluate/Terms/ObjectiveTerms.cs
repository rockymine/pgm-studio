using PgmStudio.Criteria;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;

namespace PgmStudio.Build.Composition.Evaluate.Terms;

/// <summary>The shortest walk between two wools of one team.</summary>
public sealed class WoolWoolDistance : ClosestWalk
{
    public override string Id => "wool-wool-distance";
    public override string RuleId => LayoutRules.WoolWoolDistance;
    public override Limit Limit => SpacingCriteria.WoolsApart.Limits[0];

    protected override (double? Blocks, (int, int)? A, (int, int)? B, string First, string Second) Pair(EvalContext ctx) => Closest(ctx);

    protected override string Reads(EvalContext ctx, string value)
    {
        var closest = Closest(ctx);
        return $"wools '{closest.First}' and '{closest.Second}' have a walking distance of {value} between them";
    }

    protected override IReadOnlyList<string> Subjects(EvalContext ctx) =>
        ctx.Walks.Wools.Select(w => w.Owner).ToList();

    // The closest wool pair by surface traversal, in blocks, its endpoint cells and the two wools' ids.
    private static (double? Blocks, (int, int)? A, (int, int)? B, string First, string Second) Closest(EvalContext ctx)
    {
        var ground = ctx.Walks.Ground;
        var wools = ctx.Walks.Wools.Where(w => w.Cell is not null).Select(w => (w.Id, Cell: w.Cell!.Value)).ToList();
        if (wools.Count < 2) return (null, null, null, "", "");

        double? best = null;
        (int, int)? ba = null, bb = null;
        string first = "", second = "";
        for (var i = 0; i < wools.Count; i++)
            for (var j = i + 1; j < wools.Count; j++)
                if (ground.Stand(wools[i].Cell) is { } from && ground.Stand(wools[j].Cell) is { } to
                    && Walk.Between(from, to, ground) is { } walked
                    && walked.Cost.Distance < (best ?? double.MaxValue))
                    { best = walked.Cost.Distance; ba = wools[i].Cell; bb = wools[j].Cell; first = wools[i].Id; second = wools[j].Id; }
        return (best, ba, bb, first, second);
    }
}
