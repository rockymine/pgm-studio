using PgmStudio.Build.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Lays the form of a spawn in its box.</summary>
public static class SpawnBoxEmitter
{
    /// <summary>The box of a straight spawn whose lane runs <paramref name="run"/> cells before its room.</summary>
    public static BoxSize Size(int lane, int run) =>
        new(lane, Math.Max(ShapeEmitter.MinBox(CompoundForm.I, lane).H, run + ShapeEmitter.RoomDepthCells));

    /// <summary>A spawn of the form <paramref name="form"/> docked at <paramref name="mouth"/>, or null where <paramref name="refused"/> says why.</summary>
    public static Compound? Fill(Box box, Side mouth, CompoundForm form, out Findings refused, bool flip = false)
    {
        if (!FillMenu.For(TeamRoles.Spawn).Contains(form))
        {
            refused = FillFindings.NotOffered(form, TeamRoles.Spawn);
            return null;
        }
        var size = BoxSize.Of(box.Rect, mouth);
        var (along, depth) = ShapeEmitter.MinBox(form, box.LaneWidth);
        refused = FillFindings.TooSmall(form, box.Rect, new BoxSize(along, depth), mouth);
        if (refused.Count > 0) return null;
        var (laid, width, height) = ShapeEmitter.OrientMouthTop(ShapeEmitter.Emit(form, size.Along, size.Depth, box.LaneWidth, flip), form, size.Along, size.Depth);
        return laid.Turned(mouth.NorthOnto(), width, height);
    }
}
