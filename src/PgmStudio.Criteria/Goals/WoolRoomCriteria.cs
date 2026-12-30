using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a wool room stands in a corner of the void and that the void starts at its walls.</summary>
public static class WoolRoomCriteria
{
    /// <summary>The fewest faces on the void a wool room may have.</summary>
    public const int FacesOnVoidLeast = 2;

    /// <summary>The most blocks between a door and its entrance redstone line.</summary>
    public const int MarkReach = 2;

    private static readonly Subject Rooms = Subject.Each(PieceKinds.WoolRoom) with { NotUnder = PieceKinds.Enclosure };

    /// <summary>A wool room no enclosure roofs has at least two faces on the void.</summary>
    public static readonly Criterion WoolRoomInCorner = Criterion.Complaint("wool room in corner", CriteriaGroups.Goals,
        "A wool room no enclosure roofs has at least two faces on the void.", Rooms, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.FacesOnVoid),
        Limit.Least(nameof(FacesOnVoidLeast), FacesOnVoidLeast, MeasureUnit.Count, "faces")) with { Alias = LayoutRules.WoolRoomOnGround };

    /// <summary>No face of a wool room on the void has a strip players walk along before the void.</summary>
    public static readonly Criterion WoolRoomNotWalkedRound = Criterion.Complaint("wool room not walked round", CriteriaGroups.Goals,
        "No face of a wool room on the void has a strip players walk along before the void.", Rooms, "voidAtWalls") with { Fix = "For example, shrink the ground on the sides over the void to the walls of the room." };

    /// <summary>Every wool room door opens onto a place one step from its sill.</summary>
    public static readonly Criterion WoolDoorMeetsGround = Criterion.Complaint("wool door meets ground", CriteriaGroups.Goals,
        "Every wool room door opens onto a place one step from its sill.", Rooms, "doorsMeetGround") with { Alias = LayoutRules.WoolDoorGround };

    /// <summary>A wool room shares no face with a spawn's room.</summary>
    public static readonly Criterion WoolRoomApartFromSpawn = Criterion.Complaint("wool room apart from spawn", CriteriaGroups.Goals,
        "A wool room shares no face with a spawn's room.", Rooms, "standsApartFrom") with { Against = PieceKinds.Spawn, Alias = LayoutRules.WoolRoomTouchesSpawn };

    /// <summary>A redstone line lies within <see cref="MarkReach"/> blocks of every wool room door.</summary>
    public static readonly Criterion WoolDoorMarked = Criterion.Complaint("wool door marked", CriteriaGroups.Goals,
        "A redstone line lies within MarkReach blocks of every door of a wool room no enclosure roofs.", Rooms, new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Greatest, MeasuredPlaces.Door),
        Limit.Most(nameof(MarkReach), MarkReach, MeasureUnit.Blocks)) with { Against = StampParts.Line, Fix = $"For example, add a redstone line within {MarkReach} blocks of the door." };

    /// <summary>The fewest blocks from a wool room's door to the edge of its protection: one free, then the line.</summary>
    public const int LineRoomLeast = 2;

    /// <summary>Every door of a wool room keeps <see cref="LineRoomLeast"/> blocks from the edge of its protection with ground outside.</summary>
    public static readonly Criterion WoolZoneRoomForLine = Criterion.Complaint("wool zone has room for its line", CriteriaGroups.Goals,
        "One block is free between a wool room's door and the redstone line on the edge of its protection.",
        Subject.Each(PieceKinds.WoolRoom), new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least, MeasuredPlaces.AheadOfDoor),
        Limit.Least(nameof(LineRoomLeast), LineRoomLeast, MeasureUnit.Blocks)) with
        {
            Against = PlayRegions.WoolEdge,
            Fix = $"Make the room smaller, or move the edge of its protection out until it is {LineRoomLeast} blocks past the door.",
        };

    /// <summary>Every wool room criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [WoolRoomInCorner, WoolRoomNotWalkedRound, WoolDoorMeetsGround, WoolRoomApartFromSpawn, WoolDoorMarked, WoolZoneRoomForLine];
}
