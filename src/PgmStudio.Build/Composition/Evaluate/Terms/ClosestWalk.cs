using PgmStudio.Vocabulary;
using PgmStudio.Criteria;

namespace PgmStudio.Build.Composition.Evaluate.Terms;

/// <summary>A term measuring the shortest walk between two markers, in blocks along the ground.</summary>
public abstract class ClosestWalk : SoftTerm
{
    /// <summary>The two markers with the shortest walk between them, or nulls where no pair is walked.</summary>
    protected abstract (double? Blocks, (int, int)? A, (int, int)? B, string First, string Second) Pair(EvalContext ctx);

    public override double? Value(EvalContext ctx) => Pair(ctx).Blocks;

    public override MeasureUnit Unit => MeasureUnit.Blocks;

    protected override IReadOnlyList<Evidence> Evidence(EvalContext ctx, double value, Limit limit)
    {
        var pair = Pair(ctx);
        return SurfaceNav.RouteEvidence(ctx.Walks.Ground, pair.A, pair.B, value, limit.Low);
    }
}
