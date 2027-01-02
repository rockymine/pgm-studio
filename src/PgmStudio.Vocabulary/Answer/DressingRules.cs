namespace PgmStudio.Vocabulary;

/// <summary>The rule ids a placed piece, a fluid and a path are held to.</summary>
public static class DressingRules
{
    /// <summary>A mask of a placement line does not hold, and nothing is placed there.</summary>
    /// <remarks>Either move the piece in <c>dressing.pieces</c>, or change the line in <c>dressing.placement</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain,
        Name = "placement line not held", Group = CriteriaGroups.Pieces, Verdict = Verdicts.Decline)]
    public const string PlacementLine = "DR-PLACE";

    /// <summary>A tree or an object stands less than 3 blocks from a road.</summary>
    /// <remarks>Move the tree or object in <c>dressing.pieces</c> until it is at least 3 blocks from the road.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string RoadStandoff = "DR-ROAD";

    /// <summary>The way of a team past a building is less than 8 blocks wide, and no wider way is left.</summary>
    /// <remarks>Either move the building in <c>dressing.pieces</c> until the way past one of its sides is at least 8
    /// blocks wide, or add a shape to <c>shapes</c> that widens the ground along the side.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain,
        Question = RuleQuestions.Reach)]
    public const string PassAround = "DR-PASS";

    /// <summary>A building stands across the way of a team, and the way round it asks for more placed
    /// blocks.</summary>
    /// <remarks>Move the building in <c>dressing.pieces</c> until ground is left beside one of its sides.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string SpansTheLand = "DR-SPAN";

    /// <summary>A building overlaps a road or the air over it and leaves the road in more separate runs than before,
    /// where cells of road 2 blocks apart or less are one run.</summary>
    /// <remarks>Either move the building in <c>dressing.pieces</c> off the road, or change the <c>points</c> of the
    /// road in <c>dressing.pieces</c> until the road ends at the building.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain,
        Name = "road cut by a building", Group = CriteriaGroups.Pieces, Verdict = Verdicts.Decline)]
    public const string RouteCrossed = "DR-CROSS";

    /// <summary>An end of a road lays less than half its width beside a goal, spawn, building, cave mouth, other
    /// road, door part of a stated recipe or edge of the ground beside a build zone.</summary>
    /// <remarks>Change the <c>points</c> of the road in <c>dressing.pieces</c> until half its width touches what the
    /// message names, or another goal, spawn, building, cave mouth, road or edge of the ground, at each end.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Feature, RuleConcern.Objective, RuleConcern.Spawn)]
    public const string RoadEnd = "DR-END";

    /// <summary>A building leaves no walking route between two waypoints, or makes the walking distance between
    /// them more than 10 blocks longer.</summary>
    /// <remarks>Either move the building in <c>dressing.pieces</c> off the route the finding names, or add a shape
    /// to <c>shapes</c> that opens another route around it.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string WayThrough = "DR-WAY";

    /// <summary>A building's footprint is less than 5 blocks across its shorter side.</summary>
    /// <remarks>Change the <c>corners</c> of a wing in <c>wings</c> until the footprint is at least 5 blocks across
    /// its shorter side.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure)]
    public const string FootprintFloor = "DR-SIZE";

    /// <summary>A piece overlaps kept clear ground.</summary>
    /// <remarks>Either move the piece in <c>dressing.pieces</c> until it no longer overlaps kept clear ground, or
    /// move the spawn, wool room or structure that keeps the ground clear.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Spawn, RuleConcern.Objective)]
    public const string KeptClear = "DR-KEEP";

    /// <summary>A piece overlaps the claim of a fluid, a road, a building, or a boulder or chest placed before
    /// it.</summary>
    /// <remarks>Either move the piece in <c>dressing.pieces</c> until it no longer overlaps the claim, or move the
    /// fluid, road, building, boulder or chest that holds the claim in <c>dressing.pieces</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string GroundTaken = "DR-CLAIM";

    /// <summary>A block of a tree overlaps a block of another tree, or the two blocks touch by a face. Two blocks
    /// that meet only at an edge or a corner pass.</summary>
    /// <remarks>Move one of the two trees in <c>dressing.pieces</c> until no block of it is on or beside a block of
    /// the other by a face.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature)]
    public const string TreesTouch = "DR-TOUCH";

    /// <summary>A piece has no ground under a cell it rests on, in any symmetry copy.</summary>
    /// <remarks>Either move the piece in <c>dressing.pieces</c> until every cell it rests on has ground under it, or
    /// add a shape to <c>shapes</c> that covers the cell.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Feature, RuleConcern.Terrain, KeptInMinimal = true)]
    public const string NoGround = "DR-SITE";

    /// <summary>The rise of the ground across a building's footprint is at least the height of its walls plus 2
    /// blocks for each block of pitch.</summary>
    /// <remarks>Either move the building in <c>dressing.pieces</c> onto ground that rises less than the building's
    /// height, or add a Level modifier under the footprint to <c>modifiers</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain,
        Question = RuleQuestions.Reach, Asks = "One building: is its footprint level enough?")]
    public const string SiteNotLevel = "DR-SLOPE";

    /// <summary>The ground dug out of a building's footprint is more than 3 blocks deep at one column.</summary>
    /// <remarks>Either move the building in <c>dressing.pieces</c> onto ground beside the lowest column of its
    /// footprint, or add a Level modifier under the footprint to <c>modifiers</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string SiteDug = "DR-DIG";

    /// <summary>A piece names a layer that does not have any ground.</summary>
    /// <remarks>Either set the <c>layer</c> of the piece in <c>dressing.pieces</c> to the <c>id</c> of an entry in
    /// <c>layers</c> that has ground, or set the <c>layer</c> of the piece to <c>null</c>.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Feature, RuleConcern.Terrain,
        Name = "no such layer", Group = CriteriaGroups.Pieces, Verdict = Verdicts.Decline)]
    public const string NoSuchLayer = "DR-LAYER";

    /// <summary>A piece has 8 or more blocks cut off or half or more inside something standing, or a cloud has a
    /// block inside one.</summary>
    /// <remarks>Either move the piece in <c>dressing.pieces</c> farther from what it reaches into, or change the
    /// <c>recipe</c> of the piece to one with a smaller <c>height</c> or <c>size</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain,
        Name = "piece cut off", Group = CriteriaGroups.Pieces, Verdict = Verdicts.Decline)]
    public const string PieceCut = "DR-CUT";

    /// <summary>A cloud or a goal marker has a block at or under the map's build ceiling.</summary>
    /// <remarks>Set the <c>y</c> of the cloud in <c>dressing.pieces</c> to more than the build ceiling.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.World)]
    public const string UnderCeiling = "DR-SKY";

    /// <summary>A request to save a copied tree has no cut record.</summary>
    /// <remarks>Either send the request again with <c>form</c> set to <c>template</c>, or send the request again
    /// with <c>cut</c> set to where and when the tree was cut.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Request, RuleConcern.Feature, Stops = RuleStop.Read,
        Name = "uncut copy", Group = CriteriaGroups.Reading, RefusesAt = [RuleMoments.Request])]
    public const string UncutCopy = "DR-COPY";

    /// <summary>The ground a fluid cuts away above its level is more than its stated depth in height.</summary>
    /// <remarks>Either move the fluid in <c>dressing.pieces</c> onto ground that is already level, or set the
    /// <c>level</c> of the fluid to the height of the ground it should cover.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain, RuleConcern.World)]
    public const string SteepBank = "DR-BANK";

    /// <summary>A fluid overlaps barred ground that stands no lower than the fluid level.</summary>
    /// <remarks>Either move the fluid in <c>dressing.pieces</c>, or change the line in <c>dressing.placement</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain, RuleConcern.World,
        Name = "fluid over kept clear ground", Group = CriteriaGroups.Ground)]
    public const string HeldDry = "DR-HELD";

    /// <summary>A block of an observer recipe overlaps a sign holder or its sign, and the sign keeps the place.</summary>
    /// <remarks>Either move the holder in <c>observer.signHolders</c>, or delete the block from the <c>recipes</c>
    /// entry of the observer.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.World,
        Name = "observer block under a sign", Group = CriteriaGroups.Pieces)]
    public const string UnderSign = "DR-SIGN";

    /// <summary>A boulder shares more than 65 percent of its tones with the ground round it, every grey counted as one.</summary>
    /// <remarks>Change the <c>rock</c> of the boulder's recipe in <c>dressing.recipes</c> to a material of a tone
    /// family that the ground round it does not have.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Material, RuleConcern.Terrain)]
    public const string BoulderInTheGroundsTone = "DR-TONE";

    /// <summary>The ground under a boulder is inclined more than 60 degrees at one of its columns.</summary>
    /// <remarks>Either move the boulder in <c>dressing.pieces</c>, or add a line named <c>boulder off steep ground</c> to
    /// <c>dressing.placement</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain, RuleConcern.World)]
    public const string BoulderOnAFace = "DR-STEEP";

    /// <summary>The ground round the foot of a tree has less than 50 percent soil.</summary>
    /// <remarks>Either move the tree in <c>dressing.pieces</c> onto soil, or change the <c>surface</c> of the
    /// theme round it in <c>themes</c> to a <c>banded</c> material whose first band is soil.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Material, RuleConcern.Terrain)]
    public const string TreeOnBareGround = "DR-ROOT";

    /// <summary>A paint rule asks for blocks in the air that Minecraft drops there, and the build left them out.</summary>
    /// <remarks>Change the <c>blocks</c> of the rule's mask with a <c>side</c> in <c>paint</c> to ground the plant grows
    /// on.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Material, RuleConcern.Terrain,
        Name = "plant stands", Group = CriteriaGroups.Blocks)]
    public const string PlantStands = "DR-PLANT";

    /// <summary>A field of a piece or recipe in the decoration document is not a value the studio can
    /// read.</summary>
    /// <remarks>Set the field the finding names to a value of the form it takes.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Request, RuleConcern.Feature, Stops = RuleStop.Read,
        Name = "unreadable field", Group = CriteriaGroups.Reading, RefusesAt = [RuleMoments.List])]
    public const string UnreadableField = "DR-DOC";

    /// <summary>A line of a sign is wider than the 90 pixels a sign holds, and the game cuts it off.</summary>
    /// <remarks>Either set the <c>text</c> the finding names to at most 90 pixels, or add the rest of it to <c>lines</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, Name = "sign line fits", Group = CriteriaGroups.Blocks)]
    public const string SignLineWide = "WE297";

    /// <summary>A visible armour stand overlaps a full block.</summary>
    /// <remarks>Either move the <c>at</c> of the stand the finding names into air, or set its <c>invisible</c> to <c>true</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, Name = "figure in the open", Group = CriteriaGroups.Blocks)]
    public const string FigureInBlock = "WE298";
}
