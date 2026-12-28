namespace PgmStudio.Vocabulary;

/// <summary>The rule ids a complaint about the style of a house cites.</summary>
public static class HouseStyleRules
{
    /// <summary>A doorway clears less than 2 blocks once its door head is written into its top course.</summary>
    /// <remarks>Change the <c>doorway.height</c> of the house until the doorway clears at least 2 blocks once its
    /// door head is written in.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Style, RuleConcern.Structure)]
    public const string DoorClearance = "HS2";

    /// <summary>A roof, verge or porch canopy is painted with a pattern, a log not laid, a laid block that is not a log,
    /// or grass, dirt, sand, gravel, farmland or mycelium.</summary>
    /// <remarks>Set the <c>material</c> of the rule the finding names to one block or a <c>laidLog</c> of a
    /// log.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Style, RuleConcern.Material,
        Name = "roof material", Group = CriteriaGroups.Pieces)]
    public const string RoofMaterial = "HS3";

    /// <summary>The beam ends of a house are painted in one wood, and the posts or the laid log they join in
    /// another.</summary>
    /// <remarks>Change the <c>material</c> of the rule the finding names to a log of the beams' wood.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Style, RuleConcern.Material,
        Name = "part of two materials", Group = CriteriaGroups.Pieces)]
    public const string PartMaterial = "HS4";

    /// <summary>A house is built of an ore.</summary>
    /// <remarks>Change the material the finding names to a block that is not an ore, such as stone, stained clay or
    /// wool.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Style, RuleConcern.Material,
        Name = "house of ore", Group = CriteriaGroups.Pieces)]
    public const string OreMaterial = "HS5";

    /// <summary>The ground storey of a house with a door head has no wall across the doorway's courses.</summary>
    /// <remarks>Either set the <c>doorway.head.form</c> of the house to <c>none</c>, or change the <c>open</c> of
    /// the ground storey in <c>storeys</c> until the wall is closed at a course of the doorway.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Style, RuleConcern.World,
        Name = "door without a wall", Group = CriteriaGroups.Pieces)]
    public const string DoorWithoutWall = "HS6";

    /// <summary>A house has a footing.</summary>
    /// <remarks>Set the <c>foundation.footing</c> of the house to <c>false</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Style, RuleConcern.World,
        Name = "house with a footing", Group = CriteriaGroups.Pieces)]
    public const string Footing = "HS7";

    /// <summary>The wall of a house is less than its doorway height plus 2 plus the rise of its porch canopy, in
    /// blocks.</summary>
    /// <remarks>Either set the <c>porch</c> of the house to <c>null</c>, or change the <c>clear</c> of a storey in
    /// <c>storeys</c> until the wall has at least as many courses as the porch needs.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Style, RuleConcern.Structure)]
    public const string PorchHeadroom = "HS8";

    /// <summary>A house has beam ends, and the top course of a storey under them is not a laid log.</summary>
    /// <remarks>Either change the paint until the top course of the storey is a <c>laidLog</c> of the beams' wood,
    /// or set the <c>beams</c> of the house to <c>0</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Style, RuleConcern.Structure, RuleConcern.Material,
        Name = "beams without timber", Group = CriteriaGroups.Pieces)]
    public const string BeamsWithoutTimber = "HS9";

    /// <summary>A house with a stilt storey has a plate.</summary>
    /// <remarks>Either set the <c>foundation.depth</c> of the house to <c>0</c>, or change the <c>open</c> of the
    /// ground storey in <c>storeys</c> until the wall is closed at a course of the doorway.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Style, RuleConcern.World, RuleConcern.Terrain,
        Name = "stilt house on a plate", Group = CriteriaGroups.Pieces)]
    public const string StiltFloor = "HS10";

    /// <summary>A house has beam ends, and the corners of a storey under them are not log posts.</summary>
    /// <remarks>Either set the <c>posts</c> of the storey to <c>true</c> and paint them with a log of the beams' wood,
    /// or set the <c>beams</c> of the house to <c>0</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Style, RuleConcern.Structure, RuleConcern.Material,
        Name = "beams without posts", Group = CriteriaGroups.Pieces)]
    public const string BeamsWithoutPosts = "HS11";

    /// <summary>A paint lays one block on the gable of a house and the same block on the verge of its roof.</summary>
    /// <remarks>Set the <c>material</c> of the rule that paints the gable to a block other than the verge's.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Style, RuleConcern.Material,
        Name = "gable as verge", Group = CriteriaGroups.Pieces)]
    public const string GableAsVerge = "HS12";

    /// <summary>The ground storey of a house has a laid log as its first course.</summary>
    /// <remarks>Change the <c>material</c> of the rule the finding names, or its <c>height</c> mask, until course 1 is
    /// not a laid log.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Style, RuleConcern.Structure, RuleConcern.Material,
        Name = "log at the foot", Group = CriteriaGroups.Pieces)]
    public const string LogAtTheFoot = "HS13";

    /// <summary>The roof form of a house, a wing or a porch canopy is not one of flat, gable, hip, gambrel or
    /// saltbox.</summary>
    /// <remarks>Change the <c>roof.form</c> of the house, the <c>porch.roof</c> or the <c>spec.form</c> of a wing
    /// to one of flat, gable, hip, gambrel or saltbox.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Style, RuleConcern.Structure,
        Name = "unknown roof form", Group = CriteriaGroups.Pieces)]
    public const string ShedRoof = "HS14";

    /// <summary>A storey's wall is checkered in one log, and its corner posts are cut from the same log.</summary>
    /// <remarks>Either change the checkerboard the finding names to another log, or paint the posts with a log of
    /// another wood.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Style, RuleConcern.Material,
        Name = "checker in post wood", Group = CriteriaGroups.Pieces)]
    public const string CheckerInPostWood = "HS15";

    /// <summary>A wall or gable of a house is built of a surfacing block.</summary>
    /// <remarks>Change the material the finding names to a block that is not a surfacing block.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Style, RuleConcern.Material,
        Name = "wall of a surfacing block", Group = CriteriaGroups.Pieces)]
    public const string SurfacingWall = "HS16";

    /// <summary>A wall, gable or roof of a house is built of snow or ice.</summary>
    /// <remarks>Change the material the finding names to a block that is not snow or ice.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Style, RuleConcern.Material,
        Name = "house of snow or ice", Group = CriteriaGroups.Pieces)]
    public const string SnowAndIce = "HS17";

    /// <summary>A storey above the ground has no floor, only the air a paint lays there.</summary>
    /// <remarks>Set the <c>material</c> of the rule the finding names to a material other than air.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Style, RuleConcern.Structure,
        Name = "storey without a floor", Group = CriteriaGroups.Pieces)]
    public const string FloorlessStorey = "HS18";

    /// <summary>The name of a library house is not describing words joined by hyphens and ending on a building
    /// word.</summary>
    /// <remarks>Change the <c>name</c> of the house until every word but the last is a describing word and the last
    /// is a building word.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Style, Name = "house name in the library", Group = CriteriaGroups.Pieces)]
    public const string LibraryName = "HS19";

    /// <summary>A house is built of glowstone.</summary>
    /// <remarks>Change the material the finding names to a block that is not glowstone.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Style, RuleConcern.Material,
        Name = "glowstone light", Group = CriteriaGroups.Pieces)]
    public const string GlowstoneLight = "HS23";

    /// <summary>A floor of a house is built of a checker of a dirt block and cobblestone.</summary>
    /// <remarks>Change the checker the finding names to one whose squares are not a dirt block and
    /// cobblestone.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Style, RuleConcern.Material,
        Name = "floor of dirt and cobble", Group = CriteriaGroups.Pieces)]
    public const string DirtAndCobbleFloor = "HS24";
}
