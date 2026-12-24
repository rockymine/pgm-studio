using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria on how far a house stands from goals, each a report.</summary>
public static class ClearanceCriteria
{
    /// <summary>A house stands clear of a goal's structure.</summary>
    public static readonly Criterion HouseOffGoal = OffGoal("house off goal", "A house that is no spawn or wool room keeps the limit from a goal's structure.", Subject.Building);

    /// <summary>A house stands clear of a goal's marker.</summary>
    public static readonly Criterion HouseOffGoalMarker = OffGoalMarker("house off goal marker", "A house that is no spawn or wool room keeps the limit from a goal's marker.", Subject.Building);

    /// <summary>Every one of them, each a report.</summary>
    public static readonly IReadOnlyList<Criterion> All = [HouseOffGoal, HouseOffGoalMarker];

    private static Criterion OffGoal(string name, string asks, Subject subject) =>
        Off(name, asks, subject, PlayRegions.Goal, nameof(PropCriteria.GoalLeast), PropCriteria.GoalLeast, ObjectiveRules.PropInClearance);

    private static Criterion OffGoalMarker(string name, string asks, Subject subject) =>
        Off(name, asks, subject, PlayRegions.GoalMarker, nameof(PropCriteria.GoalMarkerLeast), PropCriteria.GoalMarkerLeast, ObjectiveRules.PropInClearance);

    private static Criterion Off(string name, string asks, Subject subject, string against, string limit, int least, string alias) =>
        new(name, CriteriaGroups.Pieces, asks, subject, new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least), null,
            [Limit.Least(limit, least, MeasureUnit.Blocks)], Against: against, Alias: alias);
}
