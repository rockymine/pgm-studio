using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a monument or core still has the blocks it laid when the match loads.</summary>
public static class GoalBlockCriteria
{
    /// <summary>A monument has a block of its material left in its region.</summary>
    public static readonly Criterion MonumentLeftToBreak = new("monument left to break", CriteriaGroups.Goals,
        "A monument has a block of its material in its region, so PGM does not complete it when the match loads.",
        Subject.Map, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.OwnMaterial), Severity.Refusal, [Limit.Least("blocks to break", 1, MeasureUnit.Count, "blocks")]);

    /// <summary>No block belongs to two goals.</summary>
    public static readonly Criterion GoalsShareNoBlock = new("goals share no block", CriteriaGroups.Goals,
        "A monument or core lays no block where another monument or core laid one.",
        Subject.Map, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.LostToAGoal), Severity.Refusal, [Limit.Most("blocks shared", 0, MeasureUnit.Count, "blocks")], Alias: ObjectiveRules.GoalsShareGround);

    /// <summary>A goal keeps the blocks it laid.</summary>
    public static readonly Criterion GoalKeepsItsBlocks = Criterion.Complaint("goal keeps its blocks", CriteriaGroups.Goals,
        "No piece that is not a goal takes a block of a monument or core.", Subject.Map, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.LostByAGoal), Limit.Most("blocks lost", 0, MeasureUnit.Count, "blocks")) with { Fix = "For example, move the piece away from the goal." };

    /// <summary>Every criterion on the blocks of a goal.</summary>
    public static readonly IReadOnlyList<Criterion> All = [MonumentLeftToBreak, GoalsShareNoBlock, GoalKeepsItsBlocks];
}
