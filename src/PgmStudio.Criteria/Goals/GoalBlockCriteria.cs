using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a monument or core still has the blocks it laid when the match loads.</summary>
public static class GoalBlockCriteria
{
    /// <summary>A monument has a block of its material left in its region.</summary>
    public static readonly Criterion MonumentLeftToBreak = new("monumentLeftToBreak", CriteriaGroups.Goals,
        "A monument has a block of its material in its region, so PGM does not complete it when the match loads.",
        Subject.Map, "extent goal's own material", Severity.Refusal, [Limit.Least("blocks to break", 1, "blocks")]);

    /// <summary>No block belongs to two goals.</summary>
    public static readonly Criterion GoalsShareNoBlock = new("goalsShareNoBlock", CriteriaGroups.Goals,
        "A monument or core lays no block where another monument or core laid one.",
        Subject.Map, "extent lost to a goal", Severity.Refusal, [Limit.Most("blocks shared", 0, "blocks")], Alias: ObjectiveRules.GoalsShareGround);

    /// <summary>A goal keeps the blocks it laid.</summary>
    public static readonly Criterion GoalKeepsItsBlocks = Criterion.Complaint("goalKeepsItsBlocks", CriteriaGroups.Goals,
        "No piece that is not a goal takes a block of a monument or core.", Subject.Map, "extent lost by a goal", Limit.Most("blocks lost", 0, "blocks"));

    /// <summary>Every criterion on the blocks of a goal.</summary>
    public static readonly IReadOnlyList<Criterion> All = [MonumentLeftToBreak, GoalsShareNoBlock, GoalKeepsItsBlocks];
}
