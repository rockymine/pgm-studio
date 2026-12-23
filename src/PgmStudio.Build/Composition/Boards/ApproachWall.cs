using PgmStudio.Criteria;

namespace PgmStudio.Build.Composition.Boards;

/// <summary>The geometry an approach wall is held to (<c>ST8</c>, <c>ST11</c>): the lane mouth it bars and how far it
/// stands in front of the wool room's entrance, in blocks. The plan's lint, the sketch's seam check and the
/// composer's wall placer read the same numbers.</summary>
public static class ApproachWall
{
    /// <summary>The narrowest lane mouth an approach wall bars, in blocks: narrower is a doorway.</summary>
    public static readonly int MouthMinBlocks = (int)LayoutCriteria.ApproachWallMouth.Limits[0].Low!;

    /// <summary>The widest lane mouth an approach wall bars, in blocks: a wider one is a room.</summary>
    public static readonly int MouthMaxBlocks = (int)LayoutCriteria.ApproachWallMouth.Limits[0].High!;

    /// <summary>The nearest an approach wall stands to the wool room's entrance, in blocks.</summary>
    public const int StandoffMinBlocks = 10;

    /// <summary>The farthest an approach wall stands from the wool room's entrance, in blocks; about 15 is the
    /// seat.</summary>
    public const int StandoffMaxBlocks = 20;

    /// <summary>The rectilinear gap between two axis-aligned segments: the interval gap per axis, the larger axis
    /// winning. For parallel segments that overlap laterally it is the perpendicular standoff.</summary>
    public static int Standoff(int ax1, int az1, int ax2, int az2, int bx1, int bz1, int bx2, int bz2)
    {
        var gapX = Math.Max(0, Math.Max(Math.Min(bx1, bx2) - Math.Max(ax1, ax2), Math.Min(ax1, ax2) - Math.Max(bx1, bx2)));
        var gapZ = Math.Max(0, Math.Max(Math.Min(bz1, bz2) - Math.Max(az1, az2), Math.Min(az1, az2) - Math.Max(bz1, bz2)));
        return Math.Max(gapX, gapZ);
    }
}
