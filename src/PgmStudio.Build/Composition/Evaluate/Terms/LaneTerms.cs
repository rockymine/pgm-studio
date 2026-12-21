using PgmStudio.Vocabulary;
using PgmStudio.Geom;

namespace PgmStudio.Build.Composition.Evaluate.Terms;

/// <summary>LN2: a lane runs 20 to 60 blocks. Measured as the longest lane of the board's ground: a
/// straight strip that keeps one width between <see cref="NarrowestBlocks"/> and <see cref="WidestBlocks"/> along
/// its whole length, at least twice as long as wide and joined to other ground (<see cref="Columns.Lanes"/>). A
/// strip standing alone is an island and no lane; ground wider than a lane holds none. Null where the board has no
/// lane.</summary>
public sealed class LaneLength : SoftTerm
{
    /// <summary>The narrowest a lane is, in blocks: the corridor floor <c>G2</c> holds every passage to.</summary>
    public const int NarrowestBlocks = 10;

    /// <summary>The widest a lane is, in blocks. Wider ground is open land, not a lane.</summary>
    public const int WidestBlocks = 20;

    public override string Id => "lane-length";
    public override string RuleId => LayoutRules.LaneLength;

    /// <summary>The author's band: 20 to 60 blocks.</summary>
    public override Band? AuthoredBand => new Band(20, 60);

    public override bool LearnsFromTraced => false;

    public override double? Value(EvalContext ctx)
    {
        var board = ctx.Board;
        var lanes = Columns.Of(board.Filled.Keys.Select(column => (Column)column)).Lanes(
            (NarrowestBlocks + board.Cell - 1) / board.Cell, WidestBlocks / board.Cell);
        if (lanes.Count == 0) return null;
        return Math.Max(lanes[0].Width, lanes[0].Depth) * board.Cell;
    }

    public override MeasureUnit Unit => MeasureUnit.Blocks;

    protected override string Reads(EvalContext ctx, string value) => $"the longest lane is {value} long";
}

/// <summary>LN1: a wool lane runs about 10 blocks wide (15 on big maps). Measured as the narrowest lane on the
/// board, in blocks — the width of the tightest wool approach. A lane thinner than the authored norm is the
/// goat-path anti-pattern (a one-wide walkway a lone defender plugs); the band's floor is the narrowest lane any
/// authored map dares. Reads the per-wool lane widths the deriver stacks — no shape names.</summary>
public sealed class LaneWidth : SoftTerm
{
    public override string Id => "lane-width";
    public override string RuleId => LayoutRules.LaneWidth;

    public override double? Value(EvalContext ctx)
    {
        var shapes = ctx.Board.WoolShapes;
        if (shapes.Count == 0) return null;
        return shapes.Min(s => s.Width) * (double)ctx.Board.Cell;
    }

    public override MeasureUnit Unit => MeasureUnit.Blocks;

    protected override string Reads(EvalContext ctx, string value) =>
        $"the narrowest lane to a wool room is {value} wide";
}
