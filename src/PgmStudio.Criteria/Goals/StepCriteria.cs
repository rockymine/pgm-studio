using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that players walk without placing a block or falling.</summary>
public static class StepCriteria
{
    /// <summary>The most blocks a player may go up or down between two columns.</summary>
    public const int DifferenceMost = Player.Step;

    /// <summary>The fewest level blocks ahead of a door.</summary>
    public const int LevelLeast = 3;

    /// <summary>The largest share of a floor's sides where the ground may be higher.</summary>
    public const double SunkMost = 0.5;

    /// <summary>The careful walk of a team holds no difference past the limit.</summary>
    public static readonly Criterion WayWalked = Report("way walked", CriteriaGroups.Goals,
        "The careful walk of a team to each spawn and goal goes up and down within the limit everywhere.", Subject.Map, new MeasureAsked(MeasureName.HeightDifference, MeasureWay.CarefulWalk, MeasureValue.Greatest, MeasuredPlaces.Step));

    /// <summary>A shape that climbs is stepped off at both ends.</summary>
    public static readonly Criterion FlightArrives = Report("flight arrives", CriteriaGroups.Pieces,
        "A drawn shape that climbs meets other ground within the limit at its low and its high end.", Subject.Each(PieceKinds.Shape), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Least, MeasuredPlaces.ShapeEnd));

    /// <summary>The ground beside an entry plate is within a walk of it.</summary>
    public static readonly Criterion EntryPlateLevel = Report("entry plate level", CriteriaGroups.Pieces,
        "The flat entry plate of an enclosure lies on ground, and the ground beside it is within the limit of its height.", Subject.Region(PlayRegions.EntryPlate), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Greatest, MeasuredPlaces.Edge));

    /// <summary>A player leaves a spawn's room by steps within the limit.</summary>
    public static readonly Criterion SpawnExitWalked = Report("spawn exit walked", CriteriaGroups.Goals,
        "A way out of the room of each spawn goes up and down within the limit everywhere.", Subject.Each(PieceKinds.Spawn), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.WalkOnFoot, MeasureValue.Least, MeasuredPlaces.Step))
        with { Verdict = Severity.Complaint, Alias = LayoutRules.SpawnExitStep };

    /// <summary>No wall across the way stands close before a door.</summary>
    public static readonly Criterion DoorOffWall = Criterion.Complaint("door off wall", CriteriaGroups.Goals,
        $"A way leads {RoomFloor.AheadReach} blocks off the doors on each side of a wool room and a spawn without going up past the limit; falls are free.",
        Subject.Region(PlayRegions.DoorApproach), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.WalkOnFoot, MeasureValue.Least, MeasuredPlaces.StepUp),
        Limit.Most(nameof(DifferenceMost), DifferenceMost, MeasureUnit.Blocks)) with { Fix = "For example, lower the ground that rises ahead of the door." };

    /// <summary>No stair starts right at a door.</summary>
    public static readonly Criterion DoorLevel = Criterion.Complaint("door level", CriteriaGroups.Goals,
        "A player walks the limit straight ahead of the doors on each side of a wool room and a spawn before the ground first goes up; falls are free.",
        Subject.Region(PlayRegions.DoorApproach), new MeasureAsked(MeasureName.Distance, MeasureWay.WalkOnFoot, MeasureValue.Greatest, MeasuredPlaces.StepUp),
        Limit.Least(nameof(LevelLeast), LevelLeast, MeasureUnit.Blocks)) with { Fix = $"For example, move the first step up at least {LevelLeast} blocks ahead of the door." };

    /// <summary>A made thing's floor is not dug into the ground where players walk over it.</summary>
    public static readonly Criterion FloorNotSunk = Criterion.Complaint("floor not sunk", CriteriaGroups.Pieces,
        "The ground is higher than a floor of an object at no more than the limit of the sides a player steps over, on every floor a team's way crosses.",
        Subject.Each(PieceKinds.Object), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Ratio, MeasuredPlaces.Edge),
        Limit.Most(nameof(SunkMost), SunkMost, MeasureUnit.Share)) with { Against = Other.AnyOf(PieceKinds.OfTheGround), Fix = "For example, raise the object until the ground is level with its floor." };

    /// <summary>Every criterion of a single difference.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [WayWalked, FlightArrives, EntryPlateLevel, SpawnExitWalked, DoorOffWall, DoorLevel, FloorNotSunk];

    private static Criterion Report(string name, string group, string asks, Subject subject, MeasureAsked reads) =>
        new(name, group, asks, subject, reads, null, [Limit.Most(nameof(DifferenceMost), DifferenceMost, MeasureUnit.Blocks)]);
}
