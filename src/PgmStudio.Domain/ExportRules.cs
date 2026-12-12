using PgmStudio.Vocabulary;

namespace PgmStudio.Domain;

/// <summary>The rule ids the export gate owns itself. The rest it enforces for another document and cites
/// that document's own id — <see cref="ObjectiveRules"/> for a goal, a gamemode or a prop in a clearance,
/// and <c>DressingRules.UnreadableField</c> for a dressing document that will not parse.</summary>
public static class ExportRules
{
    /// <summary>A waypoint has no route to the rest of the waypoints.</summary>
    /// <remarks>Either add a build region to <c>zones</c> between the waypoint and the rest, or move the
    /// waypoint the finding names onto ground the other waypoints reach.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.World, RuleConcern.Terrain)]
    public const string NotTraversable = "EX1";

    /// <summary>A map has no spawn.</summary>
    /// <remarks>Add a spawn to the <c>spawns</c> of the game settings.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Spawn)]
    public const string NoSpawn = "EX2";

    /// <summary>The studio failed to write any spawn, team, wool, monument or core of a kind the game settings
    /// state.</summary>
    /// <remarks>Report the error with the <c>error</c> and <c>message</c> of the response.</remarks>
    [Rule(RuleCategory.Internal, RuleConcern.Intent, RuleConcern.World, RuleConcern.Studio)]
    public const string NotCarried = "EX3";

    /// <summary>A map with a wool, a monument or a core has no team.</summary>
    /// <remarks>Add a team to the <c>teams</c> of the game settings.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective)]
    public const string NoTeam = "EX4";

    /// <summary>The observer stand, its pad and sign holders, overlaps a block the map builds at or above its
    /// stated height.</summary>
    /// <remarks>Set the <c>globals.observerY</c> of the plan to a height above the highest block the map builds
    /// under the stand.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Intent, RuleConcern.World)]
    public const string ObserverSeated = "EX5";

    /// <summary>A map has no author.</summary>
    /// <remarks>Add an author with a <c>name</c> to the <c>meta.authors</c> of the game settings.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Intent, RuleConcern.World)]
    public const string NoAuthor = "EX6";

    /// <summary>The map file the studio writes, read back, is not the document it was written from.</summary>
    /// <remarks>Report the error with the <c>error</c> and <c>message</c> of the response.</remarks>
    [Rule(RuleCategory.Internal, RuleConcern.World, RuleConcern.Studio)]
    public const string RoundTrip = "EX7";

    /// <summary>A region the map file writes, read back, is not the part the game settings gave it: a spawn's
    /// protection, a wool room, a build area or a wool's monument.</summary>
    /// <remarks>Report the error with the <c>error</c> and <c>message</c> of the response.</remarks>
    [Rule(RuleCategory.Internal, RuleConcern.Intent, RuleConcern.World, RuleConcern.Studio)]
    public const string RegionsReadBack = "EX8";

    /// <summary>A team the map declares has no spawn.</summary>
    /// <remarks>Add a spawn for the team to the <c>spawns</c> of the game settings.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Spawn)]
    public const string TeamWithoutSpawn = "EX9";

    /// <summary>The map was exported though a rule refuses it, because the export was asked to override its
    /// refusals.</summary>
    /// <remarks>Read the refusals the export carries as complaints, and fix each one before the map is played.
    /// An export overrides its refusals only when asked with <c>override=true</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.World, RuleConcern.Studio)]
    public const string RefusalsOverridden = "EX10";
}
