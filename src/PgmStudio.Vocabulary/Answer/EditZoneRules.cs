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

    /// <summary>The void between a coast and a build region is less than 10 blocks wide, has no ground standing over
    /// it, and is not a bay the island encloses.</summary>
    /// <remarks>Either widen the <c>rect</c> of the build region in <c>zones</c> over the void, or add a build
    /// region to <c>zones</c> across the void.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Terrain, RuleConcern.Intent,
        Name = "gap between coast and zone", Group = CriteriaGroups.Zones)]
    public const string BuildZoneGap = "EZ2";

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
    [Rule(RuleCategory.Unplayable, RuleConcern.Terrain, RuleConcern.World,
        Name = "bedrock under void", Group = CriteriaGroups.Ground)]
    public const string BedrockUnderVoid = "EZ6";

    /// <summary>A column of ground over the void has no block at y 0 under it.</summary>
    /// <remarks>Add block 36 at y 0 under every column of the island to the <c>ground</c> step that lays the
    /// island.</remarks>
    [Rule(RuleCategory.Unfinished, RuleConcern.Terrain, RuleConcern.World,
        Name = "unmarked island", Group = CriteriaGroups.Ground)]
    public const string UnmarkedIsland = "EZ7";

    /// <summary>Two teams' coasts face each other at most 40 blocks apart over 5 or more rows of the front, and no
    /// build region spans more than half of the void between them.</summary>
    /// <remarks>Either widen the <c>rect</c> of the mid build region in <c>zones</c> over the rows, or add a build
    /// region to <c>zones</c> across the rows, or add a shape to <c>shapes</c> that joins the coasts.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Terrain, RuleConcern.Intent,
        Name = "crossing without a zone", Group = CriteriaGroups.Zones)]
    public const string CrossingWithoutZone = "EZ8";

    /// <summary>The mid build region ends more than 3 blocks, or more than 5 percent of the front, short of the
    /// front at both ends, and not within 3 blocks of a mid island's edges.</summary>
    /// <remarks>Either widen the <c>rect</c> of the mid build region in <c>zones</c> until its ends meet the front's
    /// ends, or shrink the <c>rect</c> until its ends meet the mid island's edges.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Terrain, RuleConcern.Intent,
        Name = "zone short of the front", Group = CriteriaGroups.Zones)]
    public const string ZoneShortOfFront = "EZ9";

    /// <summary>A map with a wool, a monument or a core has no build ceiling, so players build to the top of the
    /// world.</summary>
    /// <remarks>Add a <c>maxHeight</c> to the <c>build</c> of the game settings.</remarks>
    [Rule(RuleCategory.Unfinished, RuleConcern.Intent,
        Name = "no build ceiling", Group = CriteriaGroups.Zones)]
    public const string NoBuildCeiling = "EZ10";
}
