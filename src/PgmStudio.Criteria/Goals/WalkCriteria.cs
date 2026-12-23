using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that every team walks to what it plays for, over the ground open to it.</summary>
public static class WalkCriteria
{
    /// <summary>Every team walks from its spawns to every spawn and goal.</summary>
    public static readonly Criterion EverythingReached = new("everything reached", CriteriaGroups.Goals,
        "Every team walks from its spawns to every spawn and every goal, placing blocks where it may.", Subject.Map, new MeasureAsked(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Count, MeasuredPlaces.Unreached),
        Severity.Refusal, [], Alias: ExportRules.NotTraversable);

    /// <summary>A score box its team can win without is still walked to.</summary>
    public static readonly Criterion ScoreBoxReached = Criterion.Complaint("score box reached", CriteriaGroups.Goals,
        "A team walks to its score box even where it can score elsewhere.", Subject.Map, new MeasureAsked(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Count, MeasuredPlaces.SpareUnreached)) with { Alias = ObjectiveRules.ScoreBoxOutOfReach };

    /// <summary>The spawn kit holds the blocks each way to a goal needs.</summary>
    public static readonly Criterion KitPays = Criterion.Complaint("kit pays", CriteriaGroups.Goals,
        "The spawn kit of a team holds the blocks its cheapest way to each goal needs.", Subject.Map, new MeasureAsked(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Count, MeasuredPlaces.BeyondTheKit)) with { Alias = ObjectiveRules.WoolBeyondTheKit };

    /// <summary>A player may edit the ground they stand on outside the protected areas.</summary>
    public static readonly Criterion GroundEditable = Criterion.Complaint("ground editable", CriteriaGroups.Zones,
        "A player may place or break blocks on all ground outside the closed areas.", Subject.Map, new MeasureAsked(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, MeasuredPlaces.Uneditable)) with { Alias = EditZoneRules.DeadGround };

    /// <summary>Every criterion of the walk of a team.</summary>
    public static readonly IReadOnlyList<Criterion> All = [EverythingReached, ScoreBoxReached, KitPays, GroundEditable];
}
