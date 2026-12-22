using PgmStudio.Criteria;

namespace PgmStudio.Build;

/// <summary>The limits the dressing holds a prop to that no criterion states yet.</summary>
public static class DressingLimits
{
    /// <summary>The narrowest passage along a side of a building, in blocks.</summary>
    public const int PassAroundWidth = 8;

    /// <summary>How far apart two paved cells may lie and still be one run of road, in blocks.</summary>
    public const int RouteRunGap = 2;

    /// <summary>The shortest side of a building's footprint, in blocks.</summary>
    public const int FootprintMin = 5;

    /// <summary>How many blocks around what a building stamps stay clear of every later prop.</summary>
    public const int StructureClearance = TreeCriteria.HouseLeast - 1;

    /// <summary>How many blocks around what the map keeps clear stay free of props.</summary>
    public const int KeptClearDistance = TreeCriteria.KeptClearLeast - 1;

    /// <summary>The deepest carve a building's seat makes at one column without a complaint, in blocks.</summary>
    public const int SettleDepth = 3;

    /// <summary>How many blocks of a prop the clip cuts off from its foot before the prop counts as cut.</summary>
    public const int ClipSevered = 8;

    /// <summary>The share of a prop inside standing blocks from which the prop counts as cut.</summary>
    public const double ClipBlockedShare = 0.5;
}
