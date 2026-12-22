namespace PgmStudio.Vocabulary;

/// <summary>The rule ids a placed prop, a fluid and a stroke are held to.</summary>
public static class DressingRules
{
    /// <summary>A tree stands less than 3 blocks from a road, or a boulder rests on a road deeper than the outer
    /// ring of its footprint.</summary>
    /// <remarks>Move the tree in <c>dressing.props</c> until it is at least 3 blocks from the road. Move the
    /// boulder in <c>dressing.props</c> until no more than the outer ring of its footprint is on the
    /// road.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string RoadStandoff = "DR-ROAD";

    /// <summary>The passage along a side of a building or group of buildings is less than 8 blocks wide, and the
    /// side is not against the coast.</summary>
    /// <remarks>Either move the building in <c>dressing.props</c> until the passage along each side is at least 8
    /// blocks wide, or add a shape to <c>shapes</c> that widens the ground along the side.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string PassAround = "DR-PASS";

    /// <summary>A building or group of buildings touches the coast on two facing sides.</summary>
    /// <remarks>Move the building in <c>dressing.props</c> until the passage along one of the two sides is at
    /// least 8 blocks wide.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string SpansTheLand = "DR-SPAN";

    /// <summary>A building overlaps a road and leaves the road in more separate runs than before, where cells of
    /// road 2 blocks apart or less are one run.</summary>
    /// <remarks>Either move the building in <c>dressing.props</c> off the road, or change the <c>points</c> of the
    /// road in <c>dressing.props</c> until the road ends at the building.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string RouteCrossed = "DR-CROSS";

    /// <summary>A stroke overlaps a building inside the outer ring of the building's footprint.</summary>
    /// <remarks>Either move the building in <c>dressing.props</c> off the stroke, or change the <c>points</c> of the
    /// stroke in <c>dressing.props</c> until the stroke ends at the outer ring of the building.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Structure, RuleConcern.Feature)]
    public const string StrokeInBuilding = "DR-INSIDE";

    /// <summary>An end of a road's line is not on an objective, a spawn, a building, a cave mouth or another
    /// road, and not at the edge of the ground beside the void.</summary>
    /// <remarks>Change the <c>points</c> of the road in <c>dressing.props</c> until each end is on an objective, a
    /// spawn, a building, a cave mouth or another road, or at the edge of the ground beside the void.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Feature, RuleConcern.Objective, RuleConcern.Spawn)]
    public const string RoadEnd = "DR-END";

    /// <summary>A building leaves no walking route between two waypoints, or makes the walking distance between
    /// them more than 10 blocks longer.</summary>
    /// <remarks>Either move the building in <c>dressing.props</c> off the route the finding names, or add a shape
    /// to <c>shapes</c> that opens another route around it.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string WayThrough = "DR-WAY";

    /// <summary>A building's footprint is less than 5 blocks across its shorter side.</summary>
    /// <remarks>Change the <c>corners</c> of a wing in <c>wings</c> until the footprint is at least 5 blocks across
    /// its shorter side.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure)]
    public const string FootprintFloor = "DR-SIZE";

    /// <summary>A prop overlaps kept clear ground.</summary>
    /// <remarks>Either move the prop in <c>dressing.props</c> until it no longer overlaps kept clear ground, or
    /// move the spawn, wool room or structure that keeps the ground clear.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Spawn, RuleConcern.Objective)]
    public const string KeptClear = "DR-KEEP";

    /// <summary>A prop overlaps the claim of a fluid, a road, a building, or a boulder or chest placed before
    /// it.</summary>
    /// <remarks>Either move the prop in <c>dressing.props</c> until it no longer overlaps the claim, or move the
    /// fluid, road, building, boulder or chest that holds the claim in <c>dressing.props</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string GroundTaken = "DR-CLAIM";

    /// <summary>A block of a tree overlaps a block of another tree, or the two blocks touch by a face. Two blocks
    /// that meet only at an edge or a corner pass.</summary>
    /// <remarks>Move one of the two trees in <c>dressing.props</c> until no block of it is on or beside a block of
    /// the other by a face.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature)]
    public const string TreesTouch = "DR-TOUCH";

    /// <summary>A prop has no ground under a cell it rests on, in any symmetry copy.</summary>
    /// <remarks>Either move the prop in <c>dressing.props</c> until every cell it rests on has ground under it, or
    /// add a shape to <c>shapes</c> that covers the cell.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string NoGround = "DR-SITE";

    /// <summary>The rise of the ground across a building's footprint is at least the height of its walls plus 2
    /// blocks for each block of pitch.</summary>
    /// <remarks>Either move the building in <c>dressing.props</c> onto ground that rises less than the building's
    /// height, or add a Level modifier under the footprint to <c>modifiers</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string SiteNotLevel = "DR-SLOPE";

    /// <summary>The ground dug out of a building's footprint is more than 3 blocks deep at one column.</summary>
    /// <remarks>Either move the building in <c>dressing.props</c> onto ground beside the lowest column of its
    /// footprint, or add a Level modifier under the footprint to <c>modifiers</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string SiteDug = "DR-DIG";

    /// <summary>A prop names a layer that does not have any ground.</summary>
    /// <remarks>Either set the <c>layer</c> of the prop in <c>dressing.props</c> to the <c>id</c> of an entry in
    /// <c>layers</c> that has ground, or set the <c>layer</c> of the prop to <c>null</c>.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string NoSuchLayer = "DR-LAYER";

    /// <summary>A building or a boulder lacks a block of its stamp, another prop has 8 or more blocks
    /// cut off or half or more inside something standing, or a cloud has a block inside one.</summary>
    /// <remarks>Either move the prop in <c>dressing.props</c> farther from what it reaches into, or change the
    /// <c>style</c> of the prop to one with a smaller <c>height</c> or <c>size</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string PropCut = "DR-CUT";

    /// <summary>A cloud or an objective marker has a block at or under the map's build ceiling.</summary>
    /// <remarks>Set the <c>y</c> of the cloud in <c>dressing.props</c> to more than the build ceiling.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.World)]
    public const string UnderCeiling = "DR-SKY";

    /// <summary>A fluid touches a column of ground that has air at the fluid's level.</summary>
    /// <remarks>Either change the <c>points</c> of the fluid in <c>dressing.props</c> until it covers the ground
    /// dug beside it, or set the <c>level</c> of a basin to the lowest ground along its outline.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain, RuleConcern.World)]
    public const string DryEdge = "DR-DRY";

    /// <summary>A vine in a copied tree has no block behind one of its sides.</summary>
    /// <remarks>Set the data of the vine in the <c>body</c> of the recipe in <c>dressing.styles</c> to the one side
    /// that has a block behind it.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Feature, RuleConcern.Material)]
    public const string UnheldFace = "DR-FACE";

    /// <summary>A request to save a copied tree has no cut record.</summary>
    /// <remarks>Either send the request again with <c>form</c> set to <c>template</c>, or send the request again
    /// with <c>cut</c> set to where and when the tree was cut.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Request, RuleConcern.Feature, Stops = RuleStop.Read)]
    public const string UncutCopy = "DR-COPY";

    /// <summary>The ground a fluid cuts away above its level is more than its stated depth in height.</summary>
    /// <remarks>Either move the fluid in <c>dressing.props</c> onto ground that is already level, or set the
    /// <c>level</c> of the fluid to the height of the ground it should cover.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain, RuleConcern.World)]
    public const string SteepBank = "DR-BANK";

    /// <summary>A fluid overlaps kept clear ground that stands no lower than the fluid level.</summary>
    /// <remarks>Either move the fluid in <c>dressing.props</c> until it no longer overlaps kept clear ground, or
    /// set the <c>level</c> of the fluid to a height above the kept clear ground.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain, RuleConcern.World)]
    public const string HeldDry = "DR-HELD";

    /// <summary>A boulder has no tone family apart from those of the ground under it.</summary>
    /// <remarks>Change the <c>rock</c> of the boulder's recipe in <c>dressing.styles</c> to a material with a tone
    /// family that the ground under it does not have.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Material, RuleConcern.Terrain)]
    public const string BoulderInTheGroundsTone = "DR-TONE";

    /// <summary>The slope under a boulder is at least the angle at which its palette paints a face, or 30 degrees
    /// where the palette has no band stack by slope, or more than 45 degrees.</summary>
    /// <remarks>Move the boulder in <c>dressing.props</c> until the slope under it is less than both 45 degrees
    /// and the angle at which the palette paints a face.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain, RuleConcern.World)]
    public const string BoulderOnAFace = "DR-STEEP";

    /// <summary>The ground under the trunk of a tree is not soil.</summary>
    /// <remarks>Either move the tree in <c>dressing.props</c> onto soil, or change the <c>surface</c> of the
    /// palette under it in <c>themes</c> to a <c>banded</c> material whose first band is soil.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Material, RuleConcern.Terrain)]
    public const string TreeOnBareGround = "DR-ROOT";

    /// <summary>A field of a prop or recipe in the decoration document is not a value the studio can
    /// read.</summary>
    /// <remarks>Set the field the finding names to a value of the form it takes.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Request, RuleConcern.Feature, Stops = RuleStop.Read)]
    public const string UnreadableField = "DR-DOC";
}
