using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on how high a stated goal, door, wall or shell stands.</summary>
public static class HeightCriteria
{
    /// <summary>The least height a door leaves, in blocks.</summary>
    public const int LeastDoorHeight = 2;

    /// <summary>A monument or core hangs at most 12 blocks over the ground.</summary>
    public static readonly Criterion GoalHangsLow = Criterion.Complaint("goalHangsLow", CriteriaGroups.Goals,
        "A monument or core hangs at most 12 blocks over the ground.", Subject.Region(LayoutRoles.GoalBody), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Column, MeasureValue.Least),
        Limit.Most("float", ObjectiveDefaults.MaxFloat, MeasureUnit.Blocks)) with { Alias = ObjectiveRules.FloatCap };

    /// <summary>The door of a house leaves 2 blocks of height to walk through.</summary>
    public static readonly Criterion DoorHighEnough = Criterion.Complaint("doorHighEnough", CriteriaGroups.Pieces,
        "The door of a house leaves 2 blocks of height to walk through.", Subject.Region(LayoutRoles.DoorOpening), new MeasureAsked(MeasureName.Extent, MeasureWay.Column, MeasureValue.Greatest),
        Limit.Least(nameof(LeastDoorHeight), LeastDoorHeight, MeasureUnit.Blocks)) with { Alias = HouseStyleRules.DoorClearance };

    /// <summary>The wall of a house ends no lower than the roof of its porch.</summary>
    public static readonly Criterion WallOverItsPorch = Criterion.Complaint("wallOverItsPorch", CriteriaGroups.Pieces,
        "The wall of a house ends no lower than the roof of its porch.", Subject.Region(LayoutRoles.HouseWall), new MeasureAsked(MeasureName.HeightDifference, MeasureWay.Area, MeasureValue.Least),
        Limit.Least("wall over porch", 0, MeasureUnit.Blocks)) with { Against = LayoutRoles.PorchRoof, Alias = HouseStyleRules.PorchHeadroom };

    /// <summary>The shell of a room is at most 20 blocks high on the smallest room that carries it.</summary>
    public static readonly Criterion RoomShellUnderCeiling = Criterion.Complaint("roomShellUnderCeiling", CriteriaGroups.Goals,
        "The shell of a room is at most 20 blocks high on the smallest room that carries it.", Subject.Region(LayoutRoles.RoomShell), new MeasureAsked(MeasureName.Extent, MeasureWay.Column, MeasureValue.Greatest),
        Limit.Most("shell height", BuildCeiling.OverGround, MeasureUnit.Blocks)) with { Alias = RoomFrameRules.ShellOverCeiling };

    /// <summary>Every one of them, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        GoalHangsLow, DoorHighEnough, WallOverItsPorch, RoomShellUnderCeiling,
    ];
}
