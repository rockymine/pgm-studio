using PgmStudio.Vocabulary;

namespace PgmStudio.Vocabulary;

/// <summary>The rule ids the export gate owns itself.</summary>
public static class ExportRules
{
    /// <summary>A waypoint has no route to the rest of the waypoints.</summary>
    /// <remarks>Either add a build zone to <c>zones</c> between the waypoint and the rest, or move the
    /// waypoint the finding names onto ground the other waypoints reach.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.World, RuleConcern.Terrain, Stops = RuleStop.Finish,
        Name = "map not traversable", Group = CriteriaGroups.Goals,
        RefusesAt = [RuleMoments.Map],
        Question = RuleQuestions.Reach, Asks = "The built ground: does every team reach every spawn and goal?")]
    public const string NotTraversable = "EX1";

    /// <summary>A map has no spawn.</summary>
    /// <remarks>Add a spawn to the <c>spawns</c> of the game settings.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Spawn, Stops = RuleStop.Load,
        Name = "no spawn", Group = CriteriaGroups.Goals,
        RefusesAt = [RuleMoments.List, RuleMoments.File], KeptInMinimal = true)]
    public const string NoSpawn = "EX2";

    /// <summary>The studio failed to write any spawn, team, wool, monument or core of a kind the game settings
    /// state.</summary>
    /// <remarks>Report the error with the <c>error</c> and <c>message</c> of the response.</remarks>
    [Rule(RuleCategory.Internal, RuleConcern.Intent, RuleConcern.World, RuleConcern.Studio, Stops = RuleStop.Finish,
        Name = "goal not written", Group = CriteriaGroups.Reading, RefusesAt = [RuleMoments.File])]
    public const string NotCarried = "EX3";

    /// <summary>A map with a wool, a monument or a core has no team.</summary>
    /// <remarks>Add a team to the <c>teams</c> of the game settings.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective, Stops = RuleStop.Load,
        Name = "no team", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.File], KeptInMinimal = true)]
    public const string NoTeam = "EX4";

    /// <summary>The observer stand, its pad and sign holders, overlaps a block the map builds at or above its
    /// stated height.</summary>
    /// <remarks>Set the <c>globals.observerY</c> of the plan to a height above the highest block the map builds
    /// under the stand.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Intent, RuleConcern.World)]
    public const string ObserverSeated = "EX5";

    /// <summary>A map has no author.</summary>
    /// <remarks>Add an author with a <c>name</c> to the <c>meta.authors</c> of the game settings.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Intent, RuleConcern.World,
        Name = "no author", Group = CriteriaGroups.Reading)]
    public const string NoAuthor = "EX6";

    /// <summary>A team the map declares has no spawn.</summary>
    /// <remarks>Add a spawn for the team to the <c>spawns</c> of the game settings.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Spawn,
        Name = "team without a spawn", Group = CriteriaGroups.Goals)]
    public const string TeamWithoutSpawn = "EX9";

    /// <summary>A map was exported though a rule refused it, and the export was asked to override its
    /// refusals.</summary>
    /// <remarks>Change the map until no rule refuses it, then send the request again without
    /// <c>override</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.World, RuleConcern.Studio,
        Name = "refusals overridden", Group = CriteriaGroups.Request)]
    public const string RefusalsOverridden = "EX10";

    /// <summary>A piece reaches above y255 or below y0, and none of it is built.</summary>
    /// <remarks>Move the piece the finding names until all of it lies between y0 and y255.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.World, RuleConcern.Terrain)]
    public const string OutsideTheWorld = "EX11";

    /// <summary>A piece is not built because the piece it belongs to is not.</summary>
    /// <remarks>Move the piece it belongs to until all of it lies between y0 and y255.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.World, RuleConcern.Structure,
        Name = "piece without its parent", Group = CriteriaGroups.Pieces, Verdict = Verdicts.Decline)]
    public const string WithoutItsParent = "EX12";

    /// <summary>A check did not answer.</summary>
    /// <remarks>Either send the request the finding names, or change the map until no other rule refuses
    /// it.</remarks>
    [Rule(RuleCategory.Unfinished, RuleConcern.World,
        Name = "checks not asked", Group = CriteriaGroups.Request)]
    public const string NotAsked = "EX13";

    /// <summary>A map has both starting points and teams or spawns.</summary>
    /// <remarks>Either set <c>starts</c> of the game settings to <c>null</c>, or set <c>teams</c> and <c>spawns</c> to
    /// <c>null</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Spawn, Stops = RuleStop.Read,
        Name = "starts beside teams", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List, RuleMoments.File])]
    public const string StartsWithTeams = "EX14";

    /// <summary>A map has both starting points and a goal of a team.</summary>
    /// <remarks>Set the field the finding names to <c>null</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective, Stops = RuleStop.Read,
        Name = "team goal without teams", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List, RuleMoments.File])]
    public const string TeamGoalWithoutTeams = "EX15";

    /// <summary>A spawn, a starting point, a flag post or the observer stand states no height and has no ground to
    /// stand on.</summary>
    /// <remarks>Set the <c>height</c> the finding names to <c>{"at": y}</c>.</remarks>
    [Rule(RuleCategory.Unfinished, RuleConcern.Intent, RuleConcern.World,
        Name = "height missing", Group = CriteriaGroups.Reading)]
    public const string HeightMissing = "EX16";

    /// <summary>A spawn or a flag post states a height, and the ground it is built on sets it.</summary>
    /// <remarks>Set the <c>height</c> the finding names to <c>null</c>.</remarks>
    [Rule(RuleCategory.Unfinished, RuleConcern.Intent, RuleConcern.World,
        Name = "height unused", Group = CriteriaGroups.Reading)]
    public const string HeightUnused = "EX17";
}
