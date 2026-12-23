using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that an approach wall is crossed, never walked round, and stands apart from the wool room it guards.</summary>
public static class WallCriteria
{
    /// <summary>No ground a player stands on runs past either end of an approach wall.</summary>
    public static readonly Criterion WallNotRounded = Criterion.Complaint("wall not rounded", CriteriaGroups.Zones,
        "No ground a player stands on runs past either end of an approach wall.", Subject.Each(PieceKinds.Wall), "notRounded") with { Alias = BoardRules.WallAtJunction };

    /// <summary>An approach wall shares no face with a wool room.</summary>
    public static readonly Criterion WallApartFromWoolRoom = new("wall apart from wool room", CriteriaGroups.Zones,
        "An approach wall shares no face with a wool room.", Subject.Each(PieceKinds.Wall), null, Severity.Complaint, [],
        Against: PieceKinds.WoolRoom, Relation: "standsApartFrom", Alias: BoardRules.WallOnWoolRoom);

    /// <summary>The fewest blocks from an approach wall to a wool room.</summary>
    public const int RoomLeast = RoomFloor.AheadReach;

    /// <summary>An approach wall stands back from the wool room it guards.</summary>
    public static readonly Criterion WallBackFromWoolRoom = Criterion.Complaint("wall back from wool room", CriteriaGroups.Zones,
        "An approach wall keeps 10 blocks from a wool room.", Subject.Each(PieceKinds.Wall), new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least),
        Limit.Least(nameof(RoomLeast), RoomLeast, MeasureUnit.Blocks)) with { Against = PieceKinds.WoolRoom, Alias = LayoutRules.ApproachWallStandoff };

    /// <summary>An approach wall has air over it up to the next ground, schematic or enclosure.</summary>
    public static readonly Criterion WallHasAirOver = Criterion.Complaint("wall has air over", CriteriaGroups.Zones,
        "An approach wall has 15 blocks of air over it up to the next ground, schematic or enclosure.", Subject.Each(PieceKinds.Wall), new MeasureAsked(MeasureName.Cover, MeasureWay.Upwards, MeasureValue.Least),
        Limit.Least("air over the wall", RoomFrames.WallHeadroom, MeasureUnit.Blocks)) with { Against = Other.AnyOf([PieceKinds.Schematic, PieceKinds.Enclosure]), Alias = LayoutRules.WallUnderRoof };

    /// <summary>Every wall criterion.</summary>
    public static readonly IReadOnlyList<Criterion> All = [WallNotRounded, WallApartFromWoolRoom, WallBackFromWoolRoom, WallHasAirOver];
}
