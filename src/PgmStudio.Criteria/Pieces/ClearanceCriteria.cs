using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on how far houses, boulders and chests stand from goals and roads, each a report.</summary>
public static class ClearanceCriteria
{
    /// <summary>A house stands clear of a goal's structure.</summary>
    public static readonly Criterion HouseOffGoal = OffGoal("house off goal", "A house keeps the limit from a goal's structure.", PieceKinds.House);

    /// <summary>A house stands clear of a goal's marker.</summary>
    public static readonly Criterion HouseOffGoalMarker = OffGoalMarker("house off goal marker", "A house keeps the limit from a goal's marker.", PieceKinds.House);

    /// <summary>A boulder lies clear of a goal's structure.</summary>
    public static readonly Criterion BoulderOffGoal = OffGoal("boulder off goal", "A boulder keeps the limit from a goal's structure.", PieceKinds.Boulder);

    /// <summary>A boulder lies clear of a goal's marker.</summary>
    public static readonly Criterion BoulderOffGoalMarker = OffGoalMarker("boulder off goal marker", "A boulder keeps the limit from a goal's marker.", PieceKinds.Boulder);

    /// <summary>A chest stands clear of a goal's structure.</summary>
    public static readonly Criterion ChestOffGoal = OffGoal("chest off goal", "A chest keeps the limit from a goal's structure.", PieceKinds.Chest);

    /// <summary>A chest stands clear of a goal's marker.</summary>
    public static readonly Criterion ChestOffGoalMarker = OffGoalMarker("chest off goal marker", "A chest keeps the limit from a goal's marker.", PieceKinds.Chest);

    /// <summary>A boulder lies back from a road with all its blocks.</summary>
    public static readonly Criterion BoulderBackFromRoad = Off("boulder back from road", "Every block of a boulder keeps the limit from a road.",
        PieceKinds.Boulder, StampParts.Paving, nameof(TreeCriteria.RoadLeast), TreeCriteria.RoadLeast, DressingRules.RoadStandoff);

    /// <summary>Every one of them, each a report.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [HouseOffGoal, HouseOffGoalMarker, BoulderOffGoal, BoulderOffGoalMarker, ChestOffGoal, ChestOffGoalMarker, BoulderBackFromRoad];

    private static Criterion OffGoal(string name, string asks, string kind) =>
        Off(name, asks, kind, PlayRegions.Goal, nameof(TreeCriteria.GoalLeast), TreeCriteria.GoalLeast, ObjectiveRules.PropInClearance);

    private static Criterion OffGoalMarker(string name, string asks, string kind) =>
        Off(name, asks, kind, PlayRegions.GoalMarker, nameof(TreeCriteria.GoalMarkerLeast), TreeCriteria.GoalMarkerLeast, ObjectiveRules.PropInClearance);

    private static Criterion Off(string name, string asks, string kind, string against, string limit, int least, string alias) =>
        new(name, CriteriaGroups.Pieces, asks, Subject.Each(kind), new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least), null,
            [Limit.Least(limit, least, MeasureUnit.Blocks)], Against: against, Alias: alias);
}
