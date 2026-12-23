namespace PgmStudio.Vocabulary;

/// <summary>
/// The rule ids an objective, a gamemode or a prop beside a goal is refused by, catalogued in <c>docs/pgm/destroyables-and-cores.md</c>.
///
/// <para>These are the <b>objective's own</b> rules rather than the board's, which is why they live here and
/// not beside a check that happens to ask them: the same rule is asked of the intent, of a board's pieces at
/// the composer's gate and of the ground the rasterizer produced at the export gate, and a rule that changed
/// its name between them would be two rules. Stable forever, and kept apart from any task-tracking id.</para>
/// </summary>
public static class ObjectiveRules
{
    /// <summary>A map has no objective, and its kills pay nothing.</summary>
    /// <remarks>Either add an objective to <c>wools</c>, <c>destroyables</c>, <c>cores</c>, <c>controlPoints</c>,
    /// <c>flags</c> or <c>scoreBoxes</c> of the game settings, or set their <c>killPoints</c> to at least 1.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective,
        Name = "no objective", Group = CriteriaGroups.Goals)]
    public const string NoObjective = "PL3";

    /// <summary>A monument's form is not one of the six monument presets.</summary>
    /// <remarks>Change the <c>style</c> of the monument in <c>destroyables</c> to <c>pillar-1</c>,
    /// <c>pillar-2</c>, <c>pillar-3</c>, <c>cube-3</c>, <c>cube-4</c> or <c>block</c>.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Intent, RuleConcern.Objective, RuleConcern.Style, Stops = RuleStop.Read,
        Name = "unknown monument form", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List])]
    public const string UnknownStyle = "PL10";

    /// <summary>A wool's colour is not one of the sixteen dye names.</summary>
    /// <remarks>Either change the <c>color</c> of the wool in <c>wools</c> to one of the sixteen dye names, or set
    /// the <c>color</c> of the wool to <c>null</c>.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Intent, RuleConcern.Objective, Stops = RuleStop.Read,
        Name = "unknown wool colour", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List])]
    public const string UnknownColor = "PL14";

    /// <summary>The lava footprint or the lava height of a core is not between 2 and 5 blocks.</summary>
    /// <remarks>Set the <c>lava</c> and the <c>lavaHeight</c> of the core in <c>placements.cores</c> to between 2
    /// and 5 blocks.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.Style)]
    public const string Casing = "DC1";

    /// <summary>A monument's material is not one of obsidian, emerald block, gold block or ender stone, or an
    /// obsidian monument has more than 3 blocks.</summary>
    /// <remarks>Set the <c>materials</c> of the monument in <c>placements.destroyables</c> to obsidian on a pillar,
    /// or to emerald block, gold block or ender stone.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.Material,
        Name = "monument material", Group = CriteriaGroups.Goals)]
    public const string StyleMaterial = "DC3";

    /// <summary>A core has a leak and no float, or a float and no leak.</summary>
    /// <remarks>Either set the missing one of the <c>float</c> and the <c>leak</c> of the core in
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
        Name = "one monument per team", Group = CriteriaGroups.Goals,
        RefusesAt = [RuleMoments.File], KeptInMinimal = true)]
    public const string OneMonumentPerTeam = "OB32";

    /// <summary>A wool monument is a solid block in the scanned world, or no block touches it.</summary>
    /// <remarks>Move the monument in <c>wools.monuments</c> until its block is clear and a block touches
    /// it.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World, Stops = RuleStop.Finish,
        Name = "monument not seated", Group = CriteriaGroups.Goals,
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

    /// <summary>The air under a column of a monument or core is less than its float.</summary>
    /// <remarks>Either move what stands under the monument or core in <c>dressing.props</c>, or add
    /// <c>floatCheck</c> to the <c>stampsOff</c> of the monument or core.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World)]
    public const string FloatShort = "OB37";

    /// <summary>A wool monument has no ground under it.</summary>
    /// <remarks>Move the room piece of the spawn in <c>pieces</c> until the monument stands on ground.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.Terrain, Stops = RuleStop.Finish,
        Name = "wool monument over void", Group = CriteriaGroups.Goals,
        RefusesAt = [RuleMoments.Map], KeptInMinimal = true)]
    public const string WoolMonumentOverVoid = "OB31";

    /// <summary>A tree, boulder or building stands within 4 blocks of an objective's structure, or less than 10
    /// blocks from its marker.</summary>
    /// <remarks>Either move the tree, boulder or building in <c>dressing.props</c> farther from the objective, or
    /// move the objective's marker farther from it.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Objective, RuleConcern.Feature,
        Name = "prop in a goal's clearance", Group = CriteriaGroups.Pieces, Verdict = Verdicts.Decline)]
    public const string PropInClearance = "OB19";

    /// <summary>The float of a monument or core is more than 12 blocks.</summary>
    /// <remarks>Set the <c>float</c> of the monument or core in <c>placements.destroyables</c> or
    /// <c>placements.cores</c> to at most 12 blocks.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective)]
    public const string FloatCap = "OB22";

    /// <summary>A monument or core tops out more than 20 blocks above the average height of the ground.</summary>
    /// <remarks>Change the <c>float</c> of the monument or core in <c>placements.destroyables</c> or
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
    /// <remarks>Set the <c>location</c> of the monument in <c>monuments</c> to the block the world builds it
    /// on.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Objective, RuleConcern.World,
        Name = "monument built elsewhere", Group = CriteriaGroups.Goals)]
    public const string MonumentDerived = "OB25";

    /// <summary>A map has a monument or core, and neither a mode ladder that changes it nor the pickaxe include.</summary>
    /// <remarks>Either add an entry to <c>modes</c>, or set <c>longMatch</c> to <c>efficiency-variables</c>. Set the
    /// <c>mode_changes</c> of each monument and core to <c>true</c> for <c>modes</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.Intent,
        Name = "no mode ladder", Group = CriteriaGroups.Goals)]
    public const string NoModeLadder = "OB26";

    /// <summary>A capture point has no required setting.</summary>
    /// <remarks>Set the <c>required</c> of each capture point in <c>control_points</c> to <c>false</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, Name = "point ends the match", Group = CriteriaGroups.Goals)]
    public const string PointEndsTheMatch = "OB27";

    /// <summary>A map has a capture point that pays its owner and has no score element.</summary>
    /// <remarks>Set the <c>scoreLimit</c> of the game settings to at least 1.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective,
        Name = "point scores into nothing", Group = CriteriaGroups.Goals)]
    public const string PointScoresIntoNothing = "OB28";

    /// <summary>A capture point's capture pad or objective marker has no block that takes the colour of the team
    /// holding the point.</summary>
    /// <remarks>Delete the road or thing that covers the capture pad from <c>dressing.props</c> or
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
    /// <remarks>Either delete the roof over it from <c>layers</c> or <c>dressing.props</c>, move it in
    /// <c>placements</c> until it is at most 20 blocks from open ground, or add an enclosure over a wool room to
    /// <c>layers</c>.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World)]
    public const string GoalBuried = "OB40";

    /// <summary>A monument, core or wool room is seen from less than 15 percent of the ground within 48 blocks of
    /// walking distance of it.</summary>
    /// <remarks>Either delete the walls or roofs around it from <c>layers</c> or <c>dressing.props</c>, or move it
    /// in <c>placements.destroyables</c>, <c>placements.cores</c> or <c>placements.wools</c> into more open
    /// ground.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World)]
    public const string GoalHidden = "OB41";

    /// <summary>A team attacking a monument, core or wool room first sees it after more than 60 percent of the
    /// walking distance from its spawn.</summary>
    /// <remarks>Either delete the walls or roofs between the spawn and it from <c>layers</c> or
    /// <c>dressing.props</c>, or move it in <c>placements.destroyables</c>, <c>placements.cores</c> or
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

    /// <summary>A monument or core has a roof laid by a thing: a layer drawn for a structure, schematic or prop, a
    /// room's shell, or a placed prop.</summary>
    /// <remarks>Either delete the thing over the monument or core from <c>layers</c> or <c>dressing.props</c>, or
    /// move the monument or core in <c>placements.destroyables</c> or <c>placements.cores</c> out from under
    /// it.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Objective, RuleConcern.World)]
    public const string GoalUnderAThing = "OB51";

    /// <summary>A monument's size or a core's lava has a side under 1 block, or a monument of the form
    /// <c>block</c> states no size.</summary>
    /// <remarks>Set each side of the monument's <c>size</c>, or the core's <c>lava</c> and <c>lavaHeight</c>, to at
    /// least 1 block.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Intent, RuleConcern.Objective, RuleConcern.Style, Stops = RuleStop.Read,
        Name = "monument size without a side", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List])]
    public const string SizeWithoutSide = "OB46";

    /// <summary>A monument is more than 4 blocks along a side, and is not a seal.</summary>
    /// <remarks>Either set the <c>size</c> of the monument in <c>destroyables</c> to at most 4 blocks on each
    /// side, or set its <c>seal</c> to <c>true</c> where it barricades the way to a wool.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective, RuleConcern.Style)]
    public const string LargerThanThePresets = "OB48";

    /// <summary>A monument has no block to break round its bedrock core.</summary>
    /// <remarks>Either set the <c>core</c> of the monument in <c>destroyables</c> at least 2 blocks smaller than
    /// its <c>size</c> on every side, or set its <c>core</c> to 0 blocks on each side for a solid
    /// monument.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Intent, RuleConcern.Objective, RuleConcern.Style, Stops = RuleStop.Finish,
        Name = "bedrock core on the face", Group = CriteriaGroups.Goals, RefusesAt = [RuleMoments.List])]
    public const string CoreFillsTheGoal = "OB49";

    /// <summary>A map has teams that score, and no score limit, time limit or objective that ends the match.</summary>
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

    /// <summary>A team holding every capture point reaches the score limit in less than 120 seconds.</summary>
    /// <remarks>Change the <c>scoreLimit</c> of the game settings or the <c>points</c> of the capture points in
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

    /// <summary>A score box overlaps a capture point.</summary>
    /// <remarks>Move the <c>box</c> of the score box in <c>scoreBoxes</c> off the pad of the capture point.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Intent, RuleConcern.Objective,
        Name = "score box on a point", Group = CriteriaGroups.Goals)]
    public const string ScoreBoxOnPoint = "OB57";

    /// <summary>A capture point overlaps another capture point.</summary>
    /// <remarks>Move one of the capture points in <c>controlPoints</c> until their pads no longer overlap.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Intent, RuleConcern.Objective,
        Name = "points share ground", Group = CriteriaGroups.Goals)]
    public const string PointsShareGround = "OB58";

    /// <summary>A score box, a capture point or a kill pays less than 0 points.</summary>
    /// <remarks>Set the <c>points</c> of the score box or the capture point, or the <c>killPoints</c> of the game settings, to
    /// at least 0.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Intent, RuleConcern.Objective,
        Name = "negative points", Group = CriteriaGroups.Goals)]
    public const string NegativePoints = "OB59";

    /// <summary>A capture point is stated narrower than 3 blocks or wider than 15, and built at that limit.</summary>
    /// <remarks>Set the <c>size</c> of the capture point in <c>controlPoints</c> to between 3 and 15 blocks.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Intent, RuleConcern.Objective,
        Name = "point size", Group = CriteriaGroups.Goals)]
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
}
