using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a monument or core sits centred on the rectangular floor it stands over.</summary>
public static class AlignmentCriteria
{
    /// <summary>A goal over a rectangular floor shares the floor's odd or even width along both axes.</summary>
    public static readonly Criterion GoalCentres = Criterion.Complaint("goal centres", CriteriaGroups.Layout,
        "A goal over a rectangular floor shares the floor's odd or even width along both axes.", Subject.Region(PlayRegions.Goal), "sharesFloorWidth") with { Fix = "For example, change the floor's width to odd or even, the same as the goal's width." };

    /// <summary>A goal over a rectangular floor sits at the floor's middle along both axes.</summary>
    public static readonly Criterion GoalCentred = Criterion.Complaint("goal centred", CriteriaGroups.Layout,
        "A goal over a rectangular floor sits at the floor's middle along both axes.", Subject.Region(PlayRegions.Goal), "centredOnFloor") with { Fix = "For example, move the goal to the middle of the floor." };

    /// <summary>Every alignment criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [GoalCentres, GoalCentred];
}
