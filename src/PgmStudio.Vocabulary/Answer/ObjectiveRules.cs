namespace PgmStudio.Vocabulary;

/// <summary>The rule ids of goals, gamemodes and the pieces beside a goal, stable and catalogued.</summary>
public static class ObjectiveRules
{
    /// <summary>A map has no goal, and its kills pay nothing.</summary>
    /// <remarks>Either add a goal to <c>wools</c>, <c>destroyables</c>, <c>cores</c>, <c>controlPoints</c>,
    /// <c>flags</c> or <c>scoreBoxes</c> of the game settings, or set their <c>killPoints</c> to at least 1.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective,
        Name = "no goal", Group = CriteriaGroups.Goals)]
    public const string NoObjective = "PL3";

    /// <summary>A goal has no recipe of blocks, or names one that does not exist.</summary>
    /// <remarks>Set the <c>recipe</c> of the goal in <c>destroyables</c> or <c>cores</c> to a library recipe such as
    /// <c>pillar-3</c> or <c>core-5</c>, or to the name of a recipe of blocks in <c>dressing.recipes</c> of the
    /// layout.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Intent, RuleConcern.Objective, RuleConcern.Style, Stops = RuleStop.Read,
        Name = "unknown goal recipe", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List])]
    public const string UnknownStyle = "PL10";

    /// <summary>A wool's colour is not one of the sixteen dye names.</summary>
    /// <remarks>Either change the <c>color</c> of the wool in <c>wools</c> to one of the sixteen dye names, or set
    /// the <c>color</c> of the wool to <c>null</c>.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Intent, RuleConcern.Objective, Stops = RuleStop.Read,
        Name = "unknown wool colour", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List])]
    public const string UnknownColor = "PL14";

    /// <summary>The lava footprint or the lava height of a core is not between 2 and 5 blocks.</summary>
    /// <remarks>Set the <c>recipe</c> of the core in <c>cores</c> to one whose lava is between 2 and 5 blocks each
    /// way.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.Style)]
    public const string Casing = "DC1";

    /// <summary>A monument counted in obsidian has more than 3 blocks of it.</summary>
    /// <remarks>Either set the <c>recipe</c> of the monument in <c>destroyables</c> to a recipe of fewer obsidian
    /// blocks, or set the <c>materials</c> of the monument to another block of its recipe.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.Material,
        Name = "monument material", Group = CriteriaGroups.Goals)]
    public const string StyleMaterial = "DC3";

    /// <summary>A core has a leak and no height, or a height and no leak.</summary>
    /// <remarks>Either set the missing one of the <c>height</c> and the <c>leak</c> of the core in
    /// <c>placements.cores</c>, or set the other to <c>null</c>.</remarks>
    [Rule(RuleConcern.Objective)]
    public const string PairedKnobs = "DC2";

    /// <summary>A map has a monument or core, and its symmetry gives a number of teams other than 2.</summary>
    /// <remarks>Either set the <c>symmetry.mode</c> of the game settings to <c>rot_180</c> or a mirror, or delete
    /// the monuments from <c>destroyables</c> and the cores from <c>cores</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Objective, RuleConcern.Intent, Stops = RuleStop.Read,
        Name = "two teams only", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List], KeptInMinimal = true)]
    public const string TwoTeamOnly = "OB14";

    /// <summary>A monument or core overlaps a spawn room or a wool room.</summary>
    /// <remarks>Move the monument or core in <c>placements.destroyables</c> or <c>placements.cores</c> until its
    /// footprint overlaps no spawn room or wool room.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.Structure, Stops = RuleStop.Finish, KeptInMinimal = true)]
    public const string GoalInARoom = "OB30";

    /// <summary>A wool states more than one monument for one capturing team.</summary>
    /// <remarks>Delete every monument but one for each capturing team from <c>wools.monuments</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Objective, RuleConcern.Intent, Stops = RuleStop.Load,
        Name = "one wool monument per team", Group = CriteriaGroups.Goals,
        RefusesAt = [RuleMoments.File], KeptInMinimal = true)]
    public const string OneMonumentPerTeam = "OB32";

    /// <summary>A wool monument is a solid block in the scanned world, or no block touches it.</summary>
    /// <remarks>Move the monument in <c>wools.monuments</c> until its block is clear and a block touches
    /// it.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World, Stops = RuleStop.Finish,
        Name = "wool monument not seated", Group = CriteriaGroups.Goals,
        RefusesAt = [RuleMoments.Request], KeptInMinimal = true)]
    public const string MonumentNotSeated = "OB33";

    /// <summary>A wool does not have one monument for each team other than the team that defends it.</summary>
    /// <remarks>Either add a monument for each capturing team to <c>wools.monuments</c>, or change the wool's
    /// <c>owner</c> to the team that defends it.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Objective, RuleConcern.Intent,
        Name = "wool capturers", Group = CriteriaGroups.Goals)]
    public const string WoolCapturers = "OB34";

    /// <summary>A flag's starting post has no banner in the scanned world, so PGM will not load the map.</summary>
    /// <remarks>Move the first post in <c>flags.posts</c> until its block is a banner in the scanned
    /// world.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World, Stops = RuleStop.Load,
        Name = "flag without a banner", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.File])]
    public const string FlagWithoutBanner = "OB36";

    /// <summary>The air under a column of a monument or core is less than its height over the ground. Plants, snow layers and a
    /// chest count as air.</summary>
    /// <remarks>Either move what stands under the monument or core in <c>dressing.pieces</c>, or add
    /// <c>floatCheck</c> to the <c>stampsOff</c> of the monument or core.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World)]
    public const string FloatShort = "OB37";

    /// <summary>A wool monument has no ground under it.</summary>
    /// <remarks>Move the room piece of the spawn in <c>pieces</c> until the monument stands on ground.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.Terrain, Stops = RuleStop.Finish,
        KeptInMinimal = true)]
    public const string WoolMonumentOverVoid = "OB31";

    /// <summary>A tree, boulder or building stands within 4 blocks of a goal's structure, or less than 10
    /// blocks from its marker.</summary>
    /// <remarks>Either move the tree, boulder or building in <c>dressing.pieces</c> farther from the goal, or
    /// move the goal's marker farther from it.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Objective, RuleConcern.Feature)]
    public const string PieceInClearance = "OB19";

    /// <summary>A monument or core stands more than 12 blocks over the ground.</summary>
    /// <remarks>Set the <c>height</c> of the monument or core in <c>placements.destroyables</c> or
    /// <c>placements.cores</c> to at most 12 blocks.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective)]
    public const string FloatCap = "OB22";

    /// <summary>A monument or core tops out more than 20 blocks above the average height of the ground.</summary>
    /// <remarks>Change the <c>height</c> of the monument or core in <c>placements.destroyables</c> or
    /// <c>placements.cores</c> until its top is at most 20 blocks above the average height of the ground.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World)]
    public const string OverBuildCeiling = "OB23";

    /// <summary>A map names a gamemode that PGM does not have.</summary>
    /// <remarks>Either change the unknown entry in <c>gamemode</c> to a gamemode that PGM has, or delete it from
    /// <c>gamemode</c>.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Intent, RuleConcern.World, Stops = RuleStop.Read,
        Name = "unknown gamemode", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.File])]
    public const string UnknownGamemode = "OB20";

    /// <summary>A monument or core overlaps another monument or core, or a symmetry copy of one.</summary>
    /// <remarks>Move the monument or core in <c>placements.destroyables</c> or <c>placements.cores</c> until it no
    /// longer overlaps the other or its symmetry copy.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World, Stops = RuleStop.Finish,
        KeptInMinimal = true)]
    public const string GoalsShareGround = "OB24";

    /// <summary>The game settings state a wool monument on one block, and the world builds it on another.</summary>
    /// <remarks>Set the x and z of the monument in <c>monuments</c> to the block the world builds it
    /// on.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Objective, RuleConcern.World,
        Name = "wool monument built elsewhere", Group = CriteriaGroups.Goals)]
    public const string MonumentDerived = "OB25";

    /// <summary>A map has a monument or core, and neither a mode ladder that changes it nor the pickaxe include.</summary>
    /// <remarks>Either add an entry to <c>modes</c>, or set <c>longMatch</c> to <c>efficiency-variables</c>. Set the
    /// <c>mode_changes</c> of each monument and core to <c>true</c> for <c>modes</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.Intent,
        Name = "no mode ladder", Group = CriteriaGroups.Goals)]
    public const string NoModeLadder = "OB26";

    /// <summary>A control point has no required setting.</summary>
    /// <remarks>Set the <c>required</c> of each control point in <c>control_points</c> to <c>false</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, Name = "point ends the match", Group = CriteriaGroups.Goals)]
    public const string PointEndsTheMatch = "OB27";

    /// <summary>A map has a control point that pays its owner and has no score element.</summary>
    /// <remarks>Set the <c>scoreLimit</c> of the game settings to at least 1.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective,
        Name = "point scores into nothing", Group = CriteriaGroups.Goals)]
    public const string PointScoresIntoNothing = "OB28";

    /// <summary>A control point's capture pad or goal marker has no block that takes the colour of the team
    /// holding the point.</summary>
    /// <remarks>Delete the road or piece that covers the capture pad from <c>dressing.pieces</c> or
    /// <c>layers</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.Material,
        Name = "point never changes colour", Group = CriteriaGroups.Goals)]
    public const string PointNeverChangesColour = "OB29";

    /// <summary>The blocks a team places on its route to a wool it captures are more than its spawn kit
    /// grants.</summary>
    /// <remarks>Either add blocks to the <c>kits</c> of the team, or add ground to <c>shapes</c> across the gap the
    /// finding names.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.Spawn,
        Name = "wool beyond the kit", Group = CriteriaGroups.Goals, Verdict = Verdicts.Complaint)]
    public const string WoolBeyondTheKit = "OB39";

    /// <summary>A monument, a core, or a wool room whose roof no enclosure laid, is more than 20 blocks of walking
    /// distance from the nearest ground under open sky.</summary>
    /// <remarks>Either delete the roof over it from <c>layers</c> or <c>dressing.pieces</c>, move it in
    /// <c>placements</c> until it is at most 20 blocks from open ground, or add an enclosure over a wool room to
    /// <c>layers</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World)]
    public const string GoalBuried = "OB40";

    /// <summary>A monument, core or wool room is seen from less than 15 percent of the ground within 48 blocks of
    /// walking distance of it.</summary>
    /// <remarks>Either delete the walls or roofs around it from <c>layers</c> or <c>dressing.pieces</c>, or move it
    /// in <c>placements.destroyables</c>, <c>placements.cores</c> or <c>placements.wools</c> into more open
    /// ground.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World)]
    public const string GoalHidden = "OB41";

    /// <summary>A team attacking a monument, core or wool room first sees it after more than 60 percent of the
    /// walking distance from its spawn.</summary>
    /// <remarks>Either delete the walls or roofs between the spawn and it from <c>layers</c> or
    /// <c>dressing.pieces</c>, or move it in <c>placements.destroyables</c>, <c>placements.cores</c> or
    /// <c>placements.wools</c> where the team sees it sooner.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World)]
    public const string GoalFoundLate = "OB42";

    /// <summary>A monument or core stands 8 or more blocks over the ground round it, with fewer than 40 columns
    /// of ground within a step of where a player stands at it.</summary>
    /// <remarks>Either move the monument or core in <c>placements.destroyables</c> or <c>placements.cores</c>
    /// to under 8 blocks over the ground round it, or add ground at its height to <c>layers</c> until 40
    /// columns round it stand level.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World)]
    public const string GoalRaised = "OB50";

    /// <summary>A monument or core has a roof laid by a piece: a layer drawn for a structure, object or piece, a
    /// room's shell, or a placed piece.</summary>
    /// <remarks>Either delete the piece over the monument or core from <c>layers</c> or <c>dressing.pieces</c>, or
    /// move the monument or core in <c>placements.destroyables</c> or <c>placements.cores</c> out from under
    /// it.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World)]
    public const string GoalUnderARoof = "OB51";

    /// <summary>A core's recipe has no lava.</summary>
    /// <remarks>Either add lava blocks to <c>dressing.recipes</c> of the layout, or set the <c>recipe</c> of the core
    /// in <c>cores</c> to <c>core-5</c>.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Intent, RuleConcern.Objective, RuleConcern.Style, Stops = RuleStop.Read,
        Name = "core without lava", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List])]
    public const string CoreWithoutLava = "OB64";

    /// <summary>A core's lava has a side or the bottom open.</summary>
    /// <remarks>Add blocks of obsidian to <c>dressing.recipes</c> of the layout until the sides and the bottom of
    /// the lava are closed.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective, RuleConcern.Style, Stops = RuleStop.Read,
        Name = "core with open lava", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List])]
    public const string CoreLavaOpen = "OB65";

    /// <summary>A core's recipe has no obsidian.</summary>
    /// <remarks>Either add blocks of obsidian to <c>dressing.recipes</c> of the layout, or set the <c>recipe</c> of the
    /// core in <c>cores</c> to <c>core-5</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective, RuleConcern.Style, Stops = RuleStop.Read,
        Name = "core without obsidian", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List])]
    public const string CoreWithoutObsidian = "OB66";

    /// <summary>A monument is more than 4 blocks along a side, and is not a seal.</summary>
    /// <remarks>Either set the <c>recipe</c> of the monument in <c>destroyables</c> to one at most 4 blocks on each
    /// side, or set its <c>seal</c> to <c>true</c> where it barricades the way to a wool.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective, RuleConcern.Style)]
    public const string LargerThanThePresets = "OB48";

    /// <summary>A map has teams that score, and no score limit, time limit or goal that ends the match.</summary>
    /// <remarks>Either set the <c>scoreLimit</c> of the game settings to at least 1, or set the <c>duration</c> of its
    /// <c>timeLimit</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective, Stops = RuleStop.Finish,
        Name = "nothing ends the match", Group = CriteriaGroups.Goals,
        RefusesAt = [RuleMoments.List], KeptInMinimal = true)]
    public const string NothingEndsTheMatch = "OB52";

    /// <summary>A score box scores for a team the map does not have, so PGM will not load the map.</summary>
    /// <remarks>Set the <c>team</c> of the score box in <c>scoreBoxes</c> to the id of a team in <c>teams</c>.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Intent, RuleConcern.Objective, Stops = RuleStop.Load,
        Name = "score box of no team", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List])]
    public const string ScoreBoxTeam = "OB53";

    /// <summary>A score box has a side under 1 block.</summary>
    /// <remarks>Set the <c>box</c> of the score box in <c>scoreBoxes</c> to at least 1 block on each side.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Intent, RuleConcern.Objective, Stops = RuleStop.Read,
        Name = "score box without blocks", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List])]
    public const string ScoreBoxWithoutBlocks = "OB54";

    /// <summary>A team holding every control point reaches the score limit in less than 120 seconds.</summary>
    /// <remarks>Change the <c>scoreLimit</c> of the game settings or the <c>points</c> of the control points in
    /// <c>controlPoints</c> until the time is at least 120 seconds.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective,
        Name = "point held too soon", Group = CriteriaGroups.Goals)]
    public const string HeldTooSoon = "OB55";

    /// <summary>A score box has no route from the spawns, and its team can score elsewhere.</summary>
    /// <remarks>Either move the score box in <c>scoreBoxes</c> onto ground the spawns reach, or delete
    /// it from <c>scoreBoxes</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.World, RuleConcern.Objective,
        Name = "score box out of reach", Group = CriteriaGroups.Goals, Verdict = Verdicts.Complaint)]
    public const string ScoreBoxOutOfReach = "OB56";

    /// <summary>A score box overlaps a control point.</summary>
    /// <remarks>Move the <c>box</c> of the score box in <c>scoreBoxes</c> off the pad of the control point.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Intent, RuleConcern.Objective)]
    public const string ScoreBoxOnPoint = "OB57";

    /// <summary>A control point overlaps another control point.</summary>
    /// <remarks>Move one of the control points in <c>controlPoints</c> until their pads no longer overlap.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Intent, RuleConcern.Objective)]
    public const string PointsShareGround = "OB58";

    /// <summary>A score box, a control point or a kill pays less than 0 points.</summary>
    /// <remarks>Set the <c>points</c> of the score box or the control point, or the <c>killPoints</c> of the game settings, to
    /// at least 0.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective,
        Name = "negative points", Group = CriteriaGroups.Goals)]
    public const string NegativePoints = "OB59";

    /// <summary>A control point is stated narrower than 3 blocks or wider than 15, and built at that limit.</summary>
    /// <remarks>Set the <c>size</c> of the control point in <c>controlPoints</c> to between 3 and 15 blocks.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Intent, RuleConcern.Objective)]
    public const string PointSize = "OB60";

    /// <summary>A wool has no source in the world.</summary>
    /// <remarks>Add a spawner of the wool to <c>spawners</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World,
        Name = "wool without a source", Group = CriteriaGroups.Goals)]
    public const string WoolWithoutSource = "OB61";

    /// <summary>A wool has no source that gives it again once it is taken.</summary>
    /// <remarks>Either add a spawner of the wool to <c>spawners</c>, or add the wool's room to
    /// <c>renewables</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World,
        Name = "wool that does not refill", Group = CriteriaGroups.Goals, Verdict = Verdicts.Report)]
    public const string WoolNotRefilled = "OB62";

    /// <summary>A monument's recipe has no block a player can break of the material it counts.</summary>
    /// <remarks>Either set the monument's <c>materials</c> in <c>destroyables</c> to a material its recipe is built of,
    /// or add blocks of the material to <c>dressing.recipes</c> of the layout.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective, RuleConcern.Style, Stops = RuleStop.Read,
        Name = "monument without a block that counts", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List])]
    public const string NothingToBreak = "OB63";
}
