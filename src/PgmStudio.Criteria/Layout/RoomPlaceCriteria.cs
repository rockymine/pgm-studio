using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on where a spawn and a pad stand in their room.</summary>
public static class RoomPlaceCriteria
{
    /// <summary>A spawn stands no closer to the centre of the map than the middle of its region.</summary>
    public static readonly Criterion SpawnAtTheBack = Criterion.Complaint("spawn at the back", CriteriaGroups.Goals,
        "A spawn stands no closer to the centre of the map than the middle of its region.", Subject.Region(LayoutRoles.SpawnPlace), new MeasureAsked(MeasureName.Distance, MeasureWay.Along, MeasureValue.Least),
        Limit.Least("behind the middle", 0, MeasureUnit.Blocks)) with { Against = LayoutRoles.RoomRegion, Alias = LayoutRules.SpawnAtBack };

    /// <summary>The pad of a room keeps 1 block from the walls of the room.</summary>
    public static readonly Criterion PadOffTheWalls = Criterion.Complaint("pad off the walls", CriteriaGroups.Goals,
        "The pad of a room keeps 1 block from the walls of the room.", Subject.Region(LayoutRoles.RoomPad), new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least),
        Limit.Least("pad to wall", RoomFrames.PadWallClearance, MeasureUnit.Blocks)) with { Against = LayoutRoles.RoomInside, Alias = RoomFrameRules.PadClearance };

    /// <summary>Every one of them, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        SpawnAtTheBack, PadOffTheWalls,
    ];
}
