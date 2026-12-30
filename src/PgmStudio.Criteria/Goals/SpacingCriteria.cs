using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that monuments, cores, wools and spawns stand the walking distances apart their rules state, over the built ground.</summary>
public static class SpacingCriteria
{
    private static readonly MeasureAsked Walked = new(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Least);

    private static readonly Other OwnSpawn = new(PieceKinds.Spawn, Whose.Own);

    /// <summary>The steepest climb over a stretch of a walk to a goal, in degrees from level.</summary>
    public const int SteepestClimb = 40;

    /// <summary>How near a laid path comes to a goal's blocks, in blocks across the plan.</summary>
    public const int PathReach = 6;

    /// <summary>The share of a team's land, from its front, where no goal of the team may stand.</summary>
    public const double FrontShare = 0.25;

    /// <summary>The walk from a goal to its own team's nearest spawn.</summary>
    public static readonly Criterion GoalNearOwnSpawn = Goal("goal near own spawn",
        "A goal is walked to from its own team's nearest spawn within the limit.", Walked, OwnSpawn, new Limit("walk to own spawn", 40, 90, MeasureUnit.Blocks)) with { Alias = LayoutRules.ObjectiveSpawnDistance };

    /// <summary>The walk from a goal to its own team's nearest other goal.</summary>
    public static readonly Criterion OwnGoalsApart = Goal("own goals apart",
        "A goal is walked to from its own team's nearest other goal within the limit.", Walked, new Other(PlayRegions.Goal, Whose.Own), new Limit("walk to own goal", 35, 65, MeasureUnit.Blocks)) with { Alias = LayoutRules.OwnObjectiveSpacing };

    /// <summary>The walk from a goal to the other team's nearest goal.</summary>
    public static readonly Criterion OpposingGoalsApart = Goal("opposing goals apart",
        "A goal is walked to from the other team's nearest goal within the limit.", Walked, new Other(PlayRegions.Goal, Whose.Enemy), new Limit("walk to enemy goal", 85, 150, MeasureUnit.Blocks)) with { Alias = LayoutRules.OpposingObjectiveSpacing };

    /// <summary>The walk from a wool to its own team's nearest other wool.</summary>
    public static readonly Criterion WoolsApart = Criterion.Complaint("wools apart", CriteriaGroups.Goals,
        "A wool is walked to from its own team's nearest other wool within the limit.", Subject.Each(PieceKinds.WoolRoom), Walked,
        new Limit("walk to own wool", 50, 227, MeasureUnit.Blocks)) with { Against = new Other(PieceKinds.WoolRoom, Whose.Own), Alias = LayoutRules.WoolWoolDistance };

    /// <summary>The walk from a wool to its own team's nearest spawn.</summary>
    public static readonly Criterion WoolFromSpawn = Criterion.Complaint("wool from spawn", CriteriaGroups.Goals,
        "A wool is walked to from its own team's nearest spawn within the limit.", Subject.Each(PieceKinds.WoolRoom), Walked,
        new Limit("walk to own spawn", 30, 175, MeasureUnit.Blocks)) with { Against = OwnSpawn, Alias = LayoutRules.WoolSpawnDistance };

    /// <summary>The walk to the nearest enemy spawn over that to its own nearest spawn lies in its limit.</summary>
    public static readonly Criterion GoalSpawnRatio = Goal("goal spawn ratio",
        "The walk from a goal to the nearest enemy spawn over that to its own nearest spawn lies within the limit.", Walked, new Other(PieceKinds.Spawn, Whose.Enemy),
        new Limit("enemy walk over own walk", 3, 4, MeasureUnit.Times)) with { Over = new Divisor(Walked, OwnSpawn), Alias = LayoutRules.ObjectiveSpawnRatio };

    /// <summary>A goal's own team walks to it from its nearest spawn placing no block.</summary>
    public static readonly Criterion GoalWalkedTo = Goal("goal walked to",
        "A goal's own team walks to it from its nearest spawn placing no block.", new MeasureAsked(MeasureName.Distance, MeasureWay.FewestBlocksWalk, MeasureValue.Count, MeasuredPlaces.PlacedBlocks), OwnSpawn) with { Fix = "For example, add a stair on the way from the spawn to the goal." };

    /// <summary>The careful walk from the goal's own team's nearest spawn climbs no stretch steeper than <see cref="SteepestClimb"/>.</summary>
    public static readonly Criterion GoalClimbedGently = Goal("goal climbed gently",
        "The careful walk from a goal's own team's nearest spawn climbs no stretch as steep as the limit.", new MeasureAsked(MeasureName.HeightDifference, MeasureWay.CarefulWalk, MeasureValue.Greatest), OwnSpawn,
        Limit.Most(nameof(SteepestClimb), SteepestClimb - 1, MeasureUnit.Degrees)) with { Fix = "For example, replace the steep stretch of the way with a longer stair." };

    /// <summary>A goal stands behind the front <see cref="FrontShare"/> of its own team's land, counted from the front toward the back.</summary>
    public static readonly Criterion GoalBehindFront = Goal("goal behind front",
        "A goal stands behind the front share of its own team's land, counted from the front toward the back.", new MeasureAsked(MeasureName.Extent, MeasureWay.Along, MeasureValue.Ratio, MeasuredPlaces.TeamLand), OwnSpawn,
        Limit.Least(nameof(FrontShare), FrontShare, MeasureUnit.Share)) with { Fix = "For example, move the goal back toward its team's spawn." };

    /// <summary>On a map that lays paths, a laid path's line comes within <see cref="PathReach"/> blocks of a column the goal owns.</summary>
    public static readonly Criterion GoalOnAPath = Goal("goal on a path",
        "On a map that lays paths, a laid path comes within the limit of a column the goal owns.", new MeasureAsked(MeasureName.Distance, MeasureWay.FlatLine, MeasureValue.Least, MeasuredPlaces.Line), StampParts.Paving,
        Limit.Most(nameof(PathReach), PathReach, MeasureUnit.Blocks)) with { Fix = $"For example, lead a path to within {PathReach} blocks of the goal." };

    /// <summary>The criteria on walks between goals, wools and spawns, which a drawn board answers too.</summary>
    public static readonly IReadOnlyList<Criterion> Walks = [GoalNearOwnSpawn, OwnGoalsApart, OpposingGoalsApart, WoolsApart, WoolFromSpawn, GoalSpawnRatio];

    /// <summary>Every spacing criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        .. Walks, GoalWalkedTo, GoalClimbedGently, GoalBehindFront, GoalOnAPath,
    ];

    private static Criterion Goal(string name, string asks, MeasureAsked reads, Other? against, params Limit[] limits) =>
        Criterion.Complaint(name, CriteriaGroups.Goals, asks, Subject.Region(PlayRegions.Goal), reads, limits) with { Against = against };
}
