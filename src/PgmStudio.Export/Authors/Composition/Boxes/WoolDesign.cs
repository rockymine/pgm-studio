using PgmStudio.Build.Composition;
using PgmStudio.Criteria;
using PgmStudio.Geom;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>A drawn wool and the size of its box.</summary>
/// <param name="Fill">What its box is filled with.</param>
/// <param name="Size">The size of the box seen from the hub.</param>
public sealed record DrawnWool(WoolFill Fill, BoxSize Size);

/// <summary>Draws the form and the size of a wool.</summary>
/// <param name="lane">How wide the lane to a wool is, in cells.</param>
/// <param name="cell">How many blocks a cell is wide.</param>
/// <param name="rng">Where its draws come from.</param>
public sealed class WoolDesign(int lane, int cell, ComposeRng rng)
{
    private int MostAlong => ComposerNumbers.WoolWidth.Highest * lane;

    /// <summary>The deepest a wool box is whose lane or room is <paramref name="cells"/> wide.</summary>
    public static int MostDepth(int cells) => ComposerNumbers.WoolDepth.Highest * cells - 1;

    /// <summary>A wool for a side <paramref name="side"/> cells long whose box covers about <paramref name="land"/> cells.</summary>
    public DrawnWool Draw(int side, double land)
    {
        if (rng.NextBool(ComposerNumbers.BentWool)) return Bent(side, land);
        var mostDepth = MostDepth(Math.Max(lane, ShapeEmitter.RoomDepthCells));
        var along = Math.Clamp((int)Math.Round(ColumnRect.SquareSide(land)), lane, Math.Min(MostAlong, side));
        var depth = (int)Math.Round(land / along);
        if (depth > mostDepth || rng.NextBool(ComposerNumbers.RoomBesideLane))
        {
            var beside = WoolFill.Straight with { Placement = RoomPlacement.SideTuck };
            return new(beside, WoolBoxEmitter.Least(beside, lane));
        }
        return new(WoolFill.Straight, new(lane, Math.Clamp(depth, Math.Min(ShapeEmitter.RoomDepthCells + WallPlacer.LaneCells(cell), mostDepth), mostDepth)));
    }

    private DrawnWool Bent(int side, double land)
    {
        var form = rng.NextBool(ComposerNumbers.DonutWool) ? CompoundForm.Donut
            : rng.NextBool(ComposerNumbers.TwoLeggedWool) ? rng.Pick(new[] { CompoundForm.U, CompoundForm.H, CompoundForm.Clamp })
            : CompoundForm.L;
        var fill = WoolFill.Straight with
        {
            Family = form,
            WoolAtEnd = form switch
            {
                CompoundForm.Clamp => rng.NextBool(ComposerNumbers.ClampCornerWool),
                CompoundForm.Donut => rng.NextBool(ComposerNumbers.DonutCornerWool),
                _ => false,
            },
        };
        var twoLegged = form is not (CompoundForm.Donut or CompoundForm.L);
        var drawn = form == CompoundForm.Donut ? Donut(fill) : new DrawnWool(fill, WoolBoxEmitter.Least(fill, lane));
        var size = Grown(drawn.Size, land, twoLegged ? side : MostAlong, MostDepth(Math.Max(lane, ShapeEmitter.RoomDepthCells)));
        if (!twoLegged || size.Along <= side) return drawn with { Size = size };
        var turned = WoolFill.Straight with { Family = CompoundForm.L };
        return new(turned, WoolBoxEmitter.Least(turned, lane));
    }

    private DrawnWool Donut(WoolFill fill)
    {
        var least = WoolBoxEmitter.Least(fill, lane);
        var hole = LayoutCriteria.HoleWidth.Limits[0].LeastCells(cell);
        var entry = UpTo(lane, ComposerNumbers.DonutEntry);
        var along = UpTo(Math.Max(hole, WallPlacer.LaneCells(cell)), ComposerNumbers.DonutHoleAlong);
        var deep = UpTo(Math.Max(lane, hole), ComposerNumbers.DonutHoleDeep);
        return new(fill with { AttachmentWidth = entry },
            new(Math.Max(least.Along, Math.Max(2 * lane + along, entry + lane)), least.Depth + deep - lane));
    }

    private int UpTo(int least, Limit most) => rng.NextInt(least, Math.Max(least, most.MostCells(cell)) + 1);

    private static BoxSize Grown(BoxSize size, double land, int mostAlong, int mostDepth)
    {
        while (size.Area < land)
        {
            if (size.Along < mostAlong && (size.Along <= size.Depth || size.Depth >= mostDepth)) size = size with { Along = size.Along + 1 };
            else if (size.Depth < mostDepth) size = size with { Depth = size.Depth + 1 };
            else break;
        }
        return size;
    }
}
