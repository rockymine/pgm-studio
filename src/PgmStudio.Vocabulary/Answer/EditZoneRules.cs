namespace PgmStudio.Vocabulary;

/// <summary>The rule ids of the complaints about where a player may build and break.</summary>
public static class EditZoneRules
{
    /// <summary>A column of ground outside every protection has no build region over it and no block at height
    /// 0.</summary>
    /// <remarks>Either add a build region to <c>build.areas</c> over the column, or add a shape to <c>shapes</c>
    /// that holds a block at height 0 under it.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Terrain, RuleConcern.Intent,
        Name = "dead ground", Group = CriteriaGroups.Zones, Verdict = Verdicts.Complaint)]
    public const string DeadGround = "EZ1";

    /// <summary>A block of a core or a monument may not be broken in one of its columns under the block rule
    /// there.</summary>
    /// <remarks>Either add a build region to <c>build.areas</c> over the core or the monument, or add a shape to
    /// <c>shapes</c> that holds a block at height 0 under it.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Terrain, RuleConcern.Intent, Stops = RuleStop.Finish,
        Name = "unbreakable goal", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.Map], KeptInMinimal = true)]
    public const string UnbreakableGoal = "EZ3";

    /// <summary>No column under or beside a core lets lava be placed, so lava let out of it may not flow and the core
    /// may not leak.</summary>
    /// <remarks>Either add a build region to <c>build.areas</c> over the core and the columns round it, or add a
    /// shape to <c>shapes</c> that holds a block at height 0 under them.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Terrain, RuleConcern.Intent,
        Name = "held lava", Group = CriteriaGroups.Goals)]
    public const string HeldLava = "EZ4";

    /// <summary>A spawn, a wool or a wool monument has no ground under it on a map built over the void.</summary>
    /// <remarks>Either move it onto ground, or add a build region to <c>build.areas</c> under it.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Terrain, RuleConcern.Spawn, RuleConcern.Objective,
        Name = "objective over the void", Group = CriteriaGroups.Goals)]
    public const string OverTheVoid = "EZ5";

    /// <summary>A column with bedrock at y 0 has no ground over it.</summary>
    /// <remarks>Either add a shape to <c>shapes</c> that holds ground over the bedrock, or delete the bedrock from
    /// the <c>ground</c> step that lays it.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Terrain, RuleConcern.World)]
    public const string BedrockUnderVoid = "EZ6";

    /// <summary>A column of ground over the void has no block at y 0 under it.</summary>
    /// <remarks>Add block 36 at y 0 under every column of the island to the <c>ground</c> step that lays the
    /// island.</remarks>
    [Rule(RuleCategory.Unfinished, RuleConcern.Terrain, RuleConcern.World)]
    public const string UnmarkedIsland = "EZ7";

    /// <summary>A map with a wool, a monument or a core has no build ceiling, so players build to the top of the
    /// world.</summary>
    /// <remarks>Add a <c>maxHeight</c> to the <c>build</c> of the game settings.</remarks>
    [Rule(RuleCategory.Unfinished, RuleConcern.Intent,
        Name = "no build ceiling", Group = CriteriaGroups.Zones)]
    public const string NoBuildCeiling = "EZ10";
}
