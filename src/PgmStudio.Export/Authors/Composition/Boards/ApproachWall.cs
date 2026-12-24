using PgmStudio.Criteria;

namespace PgmStudio.Export.Authors.Composition;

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
    public const int StandoffMinBlocks = WallCriteria.RoomLeast;

    /// <summary>The farthest an approach wall stands from the wool room's entrance, in blocks; about 15 is the
    /// seat.</summary>
    public const int StandoffMaxBlocks = 20;
}
