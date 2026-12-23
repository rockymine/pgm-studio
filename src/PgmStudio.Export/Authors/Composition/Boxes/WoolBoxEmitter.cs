using PgmStudio.Build.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Lays the form of a wool in its box.</summary>
public static class WoolBoxEmitter
{
    /// <summary>The least box <paramref name="fill"/> is laid in, seen from its hub.</summary>
    public static BoxSize Least(WoolFill fill, int lane)
    {
        var (width, height) = ShapeEmitter.MinBox(fill.Family, lane, fill.Placement, woolAtEnd: fill.WoolAtEnd);
        if (fill.Family == CompoundForm.Donut && fill.AttachmentWidth > lane) height = Math.Max(height, fill.AttachmentWidth + lane);
        return Sideways(fill.Family) ? new(height, width) : new(width, height);
    }

    /// <summary>The wool of <paramref name="box"/> docked at <paramref name="mouth"/>, or null where <paramref name="refused"/> says why.</summary>
    public static Compound? Fill(Box box, Side mouth, out Findings refused)
    {
        var fill = box.Wool ?? WoolFill.Straight;
        refused = FillFindings.TooSmall(fill.Family, box.Rect, Least(fill, box.LaneWidth), mouth);
        if (refused.Count > 0) return null;
        var (along, depth) = BoxSize.Of(box.Rect, mouth);
        var (width, height) = Sideways(fill.Family) ? (depth, along) : (along, depth);
        try
        {
            var emitted = ShapeEmitter.Emit(fill.Family, width, height, box.LaneWidth, fill.Flip, fill.Placement,
                woolAtEnd: fill.WoolAtEnd, attachmentWidth: fill.AttachmentWidth, ringWalls: fill.RingWalls);
            var (laid, laidWidth, laidHeight) = ShapeEmitter.OrientMouthTop(emitted, fill.Family, width, height);
            return laid.Turned(mouth.NorthOnto(), laidWidth, laidHeight);
        }
        catch (ArgumentException reason)
        {
            refused = FillFindings.NotBuilt(reason.Message);
            return null;
        }
    }

    private static bool Sideways(CompoundForm form) => ShapeEmitter.MouthEdge(form) is Side.West or Side.East;
}
