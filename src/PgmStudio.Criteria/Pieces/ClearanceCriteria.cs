using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on how far a house stands from goals, each a report.</summary>
public static class ClearanceCriteria
{
    /// <summary>A house stands clear of a goal's structure.</summary>
    public static readonly Criterion HouseOffGoal = OffGoal("house off goal", "A house keeps the limit from the structure of a goal that is no seal.", Subject.Each(PieceKinds.House)) with { Against = PlayRegions.GoalNoSeal };

    /// <summary>A house stands clear of a goal's marker.</summary>
    public static readonly Criterion HouseOffGoalMarker = OffGoalMarker("house off goal marker", "A house keeps the limit from the marker of a goal that is no seal.", Subject.Each(PieceKinds.House)) with { Against = PlayRegions.GoalMarkerNoSeal };

    /// <summary>Every one of them, each a report.</summary>
    public static readonly IReadOnlyList<Criterion> All = [HouseOffGoal, HouseOffGoalMarker];

    private static Criterion OffGoal(string name, string asks, Subject subject) =>
        Off(name, asks, subject, PlayRegions.Goal, nameof(PlacedCriteria.GoalLeast), PlacedCriteria.GoalLeast, ObjectiveRules.PieceInClearance);

    private static Criterion OffGoalMarker(string name, string asks, Subject subject) =>
        Off(name, asks, subject, PlayRegions.GoalMarker, nameof(PlacedCriteria.GoalMarkerLeast), PlacedCriteria.GoalMarkerLeast, ObjectiveRules.PieceInClearance);

    private static Criterion Off(string name, string asks, Subject subject, string against, string limit, int least, string alias) =>
        new(name, CriteriaGroups.Pieces, asks, subject, new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least), null,
            [Limit.Least(limit, least, MeasureUnit.Blocks)], Against: against, Alias: alias);
}
