using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on how high a stated goal, door, wall or shell stands.</summary>
public static class HeightCriteria
{
    /// <summary>The least height a door leaves, in blocks.</summary>
    public const int LeastDoorHeight = Player.Height;

    /// <summary>A monument or core is raised at most 12 blocks over the ground.</summary>
    public static readonly Criterion GoalNotRaisedTooHigh = Criterion.Complaint("goal not raised too high", CriteriaGroups.Goals,
        "A monument or core is raised at most 12 blocks over the ground.", Subject.Region(LayoutRoles.GoalBody), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Column, MeasureValue.Least),
        Limit.Most("height", ObjectiveDefaults.MaxOver, MeasureUnit.Blocks)) with { Alias = ObjectiveRules.FloatCap };

    /// <summary>The door of a house leaves 2 blocks of height to walk through.</summary>
    public static readonly Criterion DoorHighEnough = Criterion.Complaint("door high enough", CriteriaGroups.Pieces,
        "The door of a house leaves 2 blocks of height to walk through.", Subject.Region(LayoutRoles.DoorOpening), new MeasureAsked(MeasureName.Extent, MeasureWay.Column, MeasureValue.Greatest),
        Limit.Least(nameof(LeastDoorHeight), LeastDoorHeight, MeasureUnit.Blocks)) with { Alias = HouseStyleRules.DoorClearance };

    /// <summary>The wall of a house ends no lower than the roof of its porch.</summary>
    public static readonly Criterion WallOverItsPorch = Criterion.Complaint("wall over its porch", CriteriaGroups.Pieces,
        "The wall of a house ends no lower than the roof of its porch.", Subject.Region(LayoutRoles.HouseWall), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Area, MeasureValue.Least),
        Limit.Least("wall over porch", 0, MeasureUnit.Blocks)) with { Against = LayoutRoles.PorchRoof, Alias = HouseStyleRules.PorchHeadroom };

    /// <summary>The shell of a room is at most 20 blocks high on the smallest room that carries it.</summary>
    public static readonly Criterion RoomShellUnderCeiling = Criterion.Complaint("room shell under ceiling", CriteriaGroups.Goals,
        "The shell of a room is at most 20 blocks high on the smallest room that carries it.", Subject.Region(LayoutRoles.RoomShell), new MeasureAsked(MeasureName.Extent, MeasureWay.Column, MeasureValue.Greatest),
        Limit.Most("shell height", BuildCeiling.OverGround, MeasureUnit.Blocks)) with { Alias = RoomFrameRules.ShellOverCeiling };

    /// <summary>The fewest blocks a cloud or marker lies over the build ceiling.</summary>
    public const int CeilingLeast = 1;

    /// <summary>The most blocks an approach wall stands over the ground beside it.</summary>
    public const int WallMost = 4;

    private static readonly MeasureAsked LowestOver = new(MeasureName.HeightDifference, MeasureWay.Area, MeasureValue.Least);

    private static readonly MeasureAsked HighestOver = new(MeasureName.HeightDifference, MeasureWay.Area, MeasureValue.Greatest);

    private static readonly MeasureAsked OverTheGroundBeside = new(MeasureName.HeightDifference, MeasureWay.Neighbours, MeasureValue.Greatest);

    /// <summary>A cloud floats over the highest block players build to.</summary>
    public static readonly Criterion CloudOverCeiling = Criterion.Complaint("cloud over ceiling", CriteriaGroups.Pieces,
        "The lowest block of a cloud lies over the build ceiling.", Subject.Each(PieceKinds.Cloud), LowestOver,
        Limit.Least(nameof(CeilingLeast), CeilingLeast, MeasureUnit.Blocks)) with { Against = LayoutRoles.BuildCeiling, Alias = DressingRules.UnderCeiling };

    /// <summary>The marker of a goal floats over the highest block players build to.</summary>
    public static readonly Criterion MarkerOverCeiling = Criterion.Complaint("marker over ceiling", CriteriaGroups.Goals,
        "The lowest block of a goal's marker lies over the build ceiling.", Subject.Each(PieceKinds.Marker), LowestOver,
        Limit.Least(nameof(CeilingLeast), CeilingLeast, MeasureUnit.Blocks)) with { Against = LayoutRoles.BuildCeiling, Alias = DressingRules.UnderCeiling };

    /// <summary>A monument or core ends no higher than players build.</summary>
    public static readonly Criterion GoalUnderCeiling = Criterion.Complaint("goal under ceiling", CriteriaGroups.Goals,
        "The highest block of a monument or core lies no higher than the build ceiling.", Subject.Region(PlayRegions.Goal), HighestOver,
        Limit.Most("over the ceiling", 0, MeasureUnit.Blocks)) with { Against = LayoutRoles.BuildCeiling, Alias = ObjectiveRules.OverBuildCeiling };

    /// <summary>The most blocks a stated build ceiling lies over the mean ground.</summary>
    public const int CeilingMost = 30;

    /// <summary>A stated build ceiling leaves room to build and stays near the ground.</summary>
    public static readonly Criterion CeilingNearGround = Criterion.Complaint("ceiling near ground", CriteriaGroups.Zones,
        "A stated build ceiling lies 20 to 30 blocks over the mean ground.", Subject.Map, new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Column, MeasureValue.Least),
        new Limit(nameof(CeilingMost), BuildCeiling.OverGround, CeilingMost, MeasureUnit.Blocks)) with { Against = LayoutRoles.BuildCeiling, Fix = "For example, set the build ceiling to a height within the limit over the mean ground." };

    /// <summary>A monument or core has the air under it that it states.</summary>
    public static readonly Criterion GoalRaisedAsStated = Criterion.Complaint("goal raised as stated", CriteriaGroups.Goals,
        "Every column under a monument or core holds as much air as its height over the ground, plants and a chest counted as air.", Subject.Region(PlayRegions.Goal), "keepsItsFloat") with { Alias = ObjectiveRules.FloatShort };

    /// <summary>An approach wall stands at most 4 blocks over the ground beside it.</summary>
    public static readonly Criterion WallNotTooHigh = Criterion.Complaint("wall not too high", CriteriaGroups.Zones,
        "An approach wall stands at most 4 blocks over the ground beside it.", Subject.Each(PieceKinds.Wall), OverTheGroundBeside,
        Limit.Most(nameof(WallMost), WallMost, MeasureUnit.Blocks)) with { Alias = LayoutRules.WallHeight };

    /// <summary>The floor of a spawn room lies one walked block over the ground beside it at most.</summary>
    public static readonly Criterion SpawnLevelWithGround = LevelWithGround("spawn level with ground",
        "The floor of a spawn room lies at most 1 block over the ground beside it.", PieceKinds.Spawn);

    /// <summary>The floor of a wool room lies one walked block over the ground beside it at most.</summary>
    public static readonly Criterion WoolRoomLevelWithGround = LevelWithGround("wool room level with ground",
        "The floor of a wool room lies at most 1 block over the ground beside it.", PieceKinds.WoolRoom);

    /// <summary>The bank of a fluid is no higher than the fluid is deep.</summary>
    public static readonly Criterion BankNotTooHigh = Criterion.Complaint("bank not too high", CriteriaGroups.Ground,
        "The ground a fluid cut away over its surface was no higher than the fluid is deep.", Subject.Each(PieceKinds.Fluid),
        new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Column, MeasureValue.Greatest),
        Limit.Most("bank over depth", 1, MeasureUnit.Times)) with
        {
            Over = new Divisor(new MeasureAsked(MeasureName.Extent, MeasureWay.Column, MeasureValue.Greatest)), Alias = DressingRules.SteepBank,
        };

    /// <summary>Every one of them, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        GoalNotRaisedTooHigh, DoorHighEnough, WallOverItsPorch, RoomShellUnderCeiling, CloudOverCeiling, MarkerOverCeiling, GoalUnderCeiling, CeilingNearGround,
        GoalRaisedAsStated, WallNotTooHigh, SpawnLevelWithGround, WoolRoomLevelWithGround, BankNotTooHigh,
    ];

    private static Criterion LevelWithGround(string name, string asks, string room) =>
        Criterion.Complaint(name, CriteriaGroups.Goals, asks, Subject.Each(room, StampParts.HouseFoundation), OverTheGroundBeside,
            Limit.Most("floor over ground", Player.Step, MeasureUnit.Blocks)) with { Alias = RoomFrameRules.StructureOnAPlinth };
}
