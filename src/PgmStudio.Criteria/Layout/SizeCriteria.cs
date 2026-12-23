using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on how large a stated wing, house, room, region, monument or core is.</summary>
public static class SizeCriteria
{
    /// <summary>The most columns a house covers.</summary>
    public const int LargestHouse = 192;

    /// <summary>A wing of a house is at least 5 blocks across.</summary>
    public static readonly Criterion WingWideEnough = Criterion.Complaint("wing wide enough", CriteriaGroups.Pieces,
        "A wing of a house is at least 5 blocks across.", Subject.Region(LayoutRoles.Wing), new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least),
        Limit.Least("wing width", RoomFrames.LeastSpan, MeasureUnit.Blocks)) with { Alias = HousePropRules.WingShape };

    /// <summary>The room of a spawn or wool is at least 5 blocks across.</summary>
    public static readonly Criterion RoomWideEnough = Criterion.Complaint("room wide enough", CriteriaGroups.Pieces,
        "The room of a spawn or wool is at least 5 blocks across.", Subject.Region(LayoutRoles.RoomPlan), new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least),
        Limit.Least("room width", RoomFrames.LeastSpan, MeasureUnit.Blocks)) with { Alias = RoomFrameRules.FootprintTooSmall };

    /// <summary>A wing of the building over a room is at least 5 blocks across.</summary>
    public static readonly Criterion RoomWingWideEnough = Criterion.Complaint("room wing wide enough", CriteriaGroups.Pieces,
        "A wing of the building over a room is at least 5 blocks across.", Subject.Region(LayoutRoles.RoomWing), new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least),
        Limit.Least("wing width", RoomFrames.LeastSpan, MeasureUnit.Blocks)) with { Alias = RoomFrameRules.FootprintTooSmall };

    /// <summary>A house covers at most 192 columns.</summary>
    public static readonly Criterion HouseNotTooLarge = Criterion.Complaint("house not too large", CriteriaGroups.Pieces,
        "A house covers at most 192 columns.", Subject.Region(LayoutRoles.HouseGround), new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count),
        Limit.Most(nameof(LargestHouse), LargestHouse, MeasureUnit.Columns)) with { Alias = HousePropRules.PastCap };

    /// <summary>The fewest blocks across a placed house.</summary>
    public const int HouseLeast = 5;

    /// <summary>A placed house is at least 5 blocks across.</summary>
    public static readonly Criterion HouseWideEnough = new("house wide enough", CriteriaGroups.Pieces,
        "A placed house is at least 5 blocks across.", Subject.Region(LayoutRoles.HousePlan), new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least), Severity.Decline,
        [Limit.Least(nameof(HouseLeast), HouseLeast, MeasureUnit.Blocks)], Alias: DressingRules.FootprintFloor);

    /// <summary>Every piece fits between the bottom and the top of the world.</summary>
    public static readonly Criterion PieceInsideWorld = Criterion.Complaint("piece inside world", CriteriaGroups.Pieces,
        "Every block of a piece lies between the bottom and the top of the world.", Subject.Map, new MeasureAsked(MeasureName.Extent, MeasureWay.Column, MeasureValue.Count))
        with { Alias = ExportRules.OutsideTheWorld };

    /// <summary>The building over a room is at most 20 blocks long.</summary>
    public static readonly Criterion RoomBuildingNotTooLong = Criterion.Complaint("room building not too long", CriteriaGroups.Pieces,
        "The building over a room is at most 20 blocks long.", Subject.Region(LayoutRoles.RoomBuilding), new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest),
        Limit.Most("building length", RoomFrames.FootprintCap, MeasureUnit.Blocks)) with { Alias = LayoutRules.BuildingFootprint };

    /// <summary>A region protected round a spawn or wool is at most 20 blocks across.</summary>
    public static readonly Criterion RoomRegionNotTooWide = Criterion.Complaint("room region not too wide", CriteriaGroups.Goals,
        "A region protected round a spawn or wool is at most 20 blocks across.", Subject.Region(LayoutRoles.RoomRegion), new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least),
        Limit.Most("region width", RoomFrames.RegionCapAcross, MeasureUnit.Blocks)) with { Alias = LayoutRules.RoomRegionSize };

    /// <summary>A region protected round a spawn or wool is at most 30 blocks long.</summary>
    public static readonly Criterion RoomRegionNotTooLong = Criterion.Complaint("room region not too long", CriteriaGroups.Goals,
        "A region protected round a spawn or wool is at most 30 blocks long.", Subject.Region(LayoutRoles.RoomRegion), new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Greatest),
        Limit.Most("region length", RoomFrames.RegionCapAlong, MeasureUnit.Blocks)) with { Alias = LayoutRules.RoomRegionSize };

    /// <summary>A monument that is no seal is at most 4 blocks long on each side.</summary>
    public static readonly Criterion MonumentNotTooLarge = Criterion.Complaint("monument not too large", CriteriaGroups.Goals,
        "A monument that is no seal is at most 4 blocks long on each side.", Subject.Region(LayoutRoles.MonumentBody), new MeasureAsked(MeasureName.Extent, MeasureWay.Box, MeasureValue.Greatest),
        Limit.Most("monument side", ObjectiveFootprint.LargestStampedSide, MeasureUnit.Blocks)) with { Alias = ObjectiveRules.LargerThanThePresets };

    /// <summary>The lava of a core is 2 to 5 blocks across.</summary>
    public static readonly Criterion CoreLavaAcross = Criterion.Complaint("core lava across", CriteriaGroups.Goals,
        "The lava of a core is 2 to 5 blocks across.", Subject.Region(LayoutRoles.CoreLava), new MeasureAsked(MeasureName.Extent, MeasureWay.Across, MeasureValue.Least),
        new Limit("lava width", ObjectiveDefaults.MinCoreLava, ObjectiveDefaults.MaxCoreLava, MeasureUnit.Blocks)) with { Alias = ObjectiveRules.Casing };

    /// <summary>The lava of a core is 2 to 5 blocks high.</summary>
    public static readonly Criterion CoreLavaHigh = Criterion.Complaint("core lava high", CriteriaGroups.Goals,
        "The lava of a core is 2 to 5 blocks high.", Subject.Region(LayoutRoles.CoreLava), new MeasureAsked(MeasureName.Extent, MeasureWay.Column, MeasureValue.Greatest),
        new Limit("lava height", ObjectiveDefaults.MinCoreLavaHeight, ObjectiveDefaults.MaxCoreLavaHeight, MeasureUnit.Blocks)) with { Alias = ObjectiveRules.Casing };

    /// <summary>Every one of them, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        WingWideEnough, RoomWideEnough, RoomWingWideEnough, HouseNotTooLarge, RoomBuildingNotTooLong, RoomRegionNotTooWide, RoomRegionNotTooLong, MonumentNotTooLarge, CoreLavaAcross, CoreLavaHigh,
        HouseWideEnough, PieceInsideWorld,
    ];
}
