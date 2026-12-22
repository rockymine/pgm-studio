using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The criteria that monuments, cores, wools and spawns stand the walking distances apart their rules state, over the built ground.</summary>
public static class SpacingCriteria
{
    private const string ToOwn = "distance walked to own";

    /// <summary>The steepest climb over a stretch of a walk to a goal, in degrees from level.</summary>
    public const int SteepestClimb = 40;

    /// <summary>How near a laid path comes to a goal's blocks, in blocks across the plan.</summary>
    public const int PathReach = 6;

    /// <summary>The share of a team's land, from its front, where no goal of the team may stand.</summary>
    public const double FrontShare = 0.25;

    /// <summary>The walk from a goal to its own team's nearest spawn.</summary>
    public static readonly Criterion GoalNearOwnSpawn = Goal("goalNearOwnSpawn",
        "A goal is walked to from its own team's nearest spawn within the limit.", ToOwn, PieceKinds.Spawn, new Limit("walk to own spawn", 40, 90, "blocks"));

    /// <summary>The walk from a goal to its own team's nearest other goal.</summary>
    public static readonly Criterion OwnGoalsApart = Goal("ownGoalsApart",
        "A goal is walked to from its own team's nearest other goal within the limit.", ToOwn, PlayRegions.Goal, new Limit("walk to own goal", 35, 65, "blocks"));

    /// <summary>The walk from a goal to the other team's nearest goal.</summary>
    public static readonly Criterion OpposingGoalsApart = Goal("opposingGoalsApart",
        "A goal is walked to from the other team's nearest goal within the limit.", "distance walked to enemy", PlayRegions.Goal, new Limit("walk to enemy goal", 85, 150, "blocks"));

    /// <summary>The walk from a wool to its own team's nearest other wool.</summary>
    public static readonly Criterion WoolsApart = Criterion.Complaint("woolsApart", CriteriaGroups.Goals,
        "A wool is walked to from its own team's nearest other wool within the limit.", Subject.Each(PieceKinds.WoolRoom), ToOwn,
        new Limit("walk to own wool", 50, 227, "blocks")) with { Against = PieceKinds.WoolRoom };

    /// <summary>The walk from a wool to its own team's nearest spawn.</summary>
    public static readonly Criterion WoolFromSpawn = Criterion.Complaint("woolFromSpawn", CriteriaGroups.Goals,
        "A wool is walked to from its own team's nearest spawn within the limit.", Subject.Each(PieceKinds.WoolRoom), ToOwn,
        new Limit("walk to own spawn", 29, 176, "blocks")) with { Against = PieceKinds.Spawn };

    /// <summary>The walk to the nearest enemy spawn over that to its own nearest spawn lies in its limit.</summary>
    public static readonly Criterion GoalSpawnRatio = Goal("goalSpawnRatio",
        "The walk from a goal to the nearest enemy spawn over that to its own nearest spawn lies within the limit.", "distance walked to enemy", PieceKinds.Spawn,
        new Limit("enemy walk over own walk", 3, 4, "times")) with { Over = ToOwn };

    /// <summary>Each team walks from a spawn to beside the goal, and its own team places no block.</summary>
    public static readonly Criterion GoalWalkedTo = Goal("goalWalkedTo",
        "Every team walks from a spawn to beside a goal, and the goal's own team places no block on the way.", "distance walked by every team", PieceKinds.Spawn);

    /// <summary>The careful walk from the goal's own team's nearest spawn climbs no stretch steeper than <see cref="SteepestClimb"/>.</summary>
    public static readonly Criterion GoalClimbedGently = Goal("goalClimbedGently",
        "The careful walk from a goal's own team's nearest spawn climbs no stretch as steep as the limit.", "heightDifference walked", PieceKinds.Spawn,
        Limit.Most(nameof(SteepestClimb), SteepestClimb - 1, "degrees"));

    /// <summary>A goal stands behind the front <see cref="FrontShare"/> of its own team's land, counted from the front toward the back.</summary>
    public static readonly Criterion GoalBehindFront = Goal("goalBehindFront",
        "A goal stands behind the front share of its own team's land, counted from the front toward the back.", "extent team land", null,
        Limit.Least(nameof(FrontShare), FrontShare, "share"));

    /// <summary>On a map that lays paths, a laid path's line comes within <see cref="PathReach"/> blocks of a column the goal owns.</summary>
    public static readonly Criterion GoalOnAPath = Goal("goalOnAPath",
        "On a map that lays paths, a laid path comes within the limit of a column the goal owns.", "distance to line", StampParts.Paving,
        Limit.Most(nameof(PathReach), PathReach, "blocks"));

    /// <summary>Every spacing criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
    [
        GoalNearOwnSpawn, OwnGoalsApart, OpposingGoalsApart, WoolsApart, WoolFromSpawn, GoalSpawnRatio, GoalWalkedTo, GoalClimbedGently, GoalBehindFront, GoalOnAPath,
    ];

    private static Criterion Goal(string name, string asks, string reads, string? against, params Limit[] limits) =>
        Criterion.Complaint(name, CriteriaGroups.Goals, asks, Subject.Region(PlayRegions.Goal), reads, limits) with { Against = against };
}
