namespace PgmStudio.Vocabulary;

/// <summary>The sketch document's own rule ids — what a layout is refused for, and what it is told about a
/// layout that builds but does not build what it says. Served by <c>GET /api/rules</c> from the docstrings
/// here, the way every gate family's are.</summary>
public static class SketchRules
{
    /// <summary>The extent of a layout across its symmetry copies is more than 4,000,000 columns.</summary>
    /// <remarks>Either delete a shape from <c>shapes</c>, or move the shape closer to the symmetry centre until the
    /// layout covers fewer columns.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board, RuleConcern.Studio, Stops = RuleStop.Read,
        Name = "board too large", Group = CriteriaGroups.Ground,
        RefusesAt = [RuleMoments.List], KeptInMinimal = true)]
    public const string BoardTooLarge = "SK2";

    /// <summary>The extent, in columns, that <see cref="BoardTooLarge"/> refuses past.</summary>
    public const int MaxBoardColumns = 4_000_000;

    /// <summary>A layout names a shape kind, mirror mode, theme, shape or group that does not
    /// exist.</summary>
    /// <remarks>Either change the field the finding names to a name that exists, or add the theme to
    /// <c>themes</c>.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Board, RuleConcern.Terrain, RuleConcern.Theme, Stops = RuleStop.Read,
        Name = "names nothing", Group = CriteriaGroups.Ground, RefusesAt = [RuleMoments.List])]
    public const string NamesNothing = "SK3";

    /// <summary>A shape or mask area lacks a field it reads, a polygon has fewer than 3 points, a polyline fewer
    /// than 2, or an ellipse or polyline has a radius of 0 blocks or less.</summary>
    /// <remarks>Either set the missing field, or set the <c>radius</c> to more than 0, or add points to
    /// <c>vertices</c> until it has at least 3, or delete the shape from <c>shapes</c> or the area from <c>areas</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board, RuleConcern.Terrain, Stops = RuleStop.Read,
        Name = "shape draws nothing", Group = CriteriaGroups.Ground, RefusesAt = [RuleMoments.List])]
    public const string DrawsNothing = "SK4";

    /// <summary>The floor of a shape is less than 0 blocks, or its top is more than 255 blocks, or its thickness is
    /// less than 0.</summary>
    /// <remarks>Change the <c>floor</c> and the <c>height</c> of the shape until the floor is at least 0, the
    /// thickness is at least 0 and the top is at most 255 blocks.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board, RuleConcern.Terrain, RuleConcern.World,
        Name = "unbuildable height", Group = CriteriaGroups.Ground)]
    public const string UnbuildableHeight = "SK5";

    /// <summary>A map has no stored sketch.</summary>
    /// <remarks>Either send a sketch for the map, or send a plan for the map to compile, then send the request
    /// again.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, RuleConcern.Board, Stops = RuleStop.Read,
        Name = "no stored sketch", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string NothingStored = "SK6";

    /// <summary>A stored sketch has no shape that draws ground.</summary>
    /// <remarks>Either add a shape to <c>shapes</c> that encloses ground, or change a shape the finding names until
    /// it encloses ground.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board, RuleConcern.Terrain, Stops = RuleStop.Read,
        Name = "nothing drawn", Group = CriteriaGroups.Ground, RefusesAt = [RuleMoments.List], KeptInMinimal = true)]
    public const string NothingDrawn = "SK7";

    /// <summary>A sketch has no themes, no terraform and no props.</summary>
    /// <remarks>Either add a theme to <c>themes</c>, or add a modifier to <c>modifiers</c>, or add a prop
    /// to <c>dressing.props</c>.</remarks>
    [Rule(RuleCategory.Unfinished, RuleConcern.Terrain, RuleConcern.World,
        Name = "sketch without a finish", Group = CriteriaGroups.Ground)]
    public const string NoFinish = "SK8";

    /// <summary>A shape overlaps another shape on one layer, and its floor is at or above the top of the
    /// other.</summary>
    /// <remarks>Either move the upper shape to a layer of its own in <c>layers</c>, or delete the shape below it
    /// from <c>shapes</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain, Name = "stacked in one layer", Group = CriteriaGroups.Ground,
        Verdict = Verdicts.Decline)]
    public const string StackedInOneLayer = "SK9";

    /// <summary>Two layers share more than 1 course in the same column.</summary>
    /// <remarks>Either set the <c>base_y</c> of the upper layer to the top of the layer below it, or change the
    /// <c>height</c> of a shape on the layer below until the layers share at most 1 course.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain, Name = "layers overlap", Group = CriteriaGroups.Ground)]
    public const string LayersOverlap = "SK10";

    /// <summary>A layout has more than 1 group with the same id.</summary>
    /// <remarks>Change the <c>id</c> of each duplicate group in <c>groups</c> to one that no other group
    /// has.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain, Name = "group id twice", Group = CriteriaGroups.Ground)]
    public const string GroupIdTwice = "SK12";

    /// <summary>The band of a polyline overlaps itself.</summary>
    /// <remarks>Either split the polyline at the turn into two polylines in <c>shapes</c>, or change the
    /// <c>vertices</c> of the polyline until the turn is wider than its band.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain, Name = "stroke laps itself", Group = CriteriaGroups.Ground,
        Verdict = Verdicts.Report)]
    public const string StrokeLapsItself = "SK25";

    /// <summary>The edge of a polyline has a <c>rough</c> that moves by more than 0.3 of its <c>cell</c>.</summary>
    /// <remarks>Either set the <c>cell</c> of its <c>rough</c> to at least the number the finding names, or set the
    /// <c>share</c> to less.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain, Name = "rough edge comes loose", Group = CriteriaGroups.Ground)]
    public const string RoughEdgeLoose = "SK40";

    /// <summary>An island of 16 or more places has open sky over it, stands over other ground and has no route of
    /// steps of at most 2 blocks to the largest island.</summary>
    /// <remarks>Add a shape to <c>shapes</c> that joins the island to the largest island in steps of at most 2
    /// blocks.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Terrain, RuleConcern.World,
        Name = "island not reached", Group = CriteriaGroups.Ground, Verdict = Verdicts.Report)]
    public const string MassUnreached = "SK11";

    /// <summary>An override add overlaps a taller override add that covers more columns and states another
    /// theme.</summary>
    /// <remarks>Either set the <c>theme</c> of the smaller shape to the <c>theme</c> of the taller shape, or change
    /// the <c>height</c> of the smaller shape until its top is at least the top of the taller shape.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain, RuleConcern.Theme,
        Name = "theme hidden under another", Group = CriteriaGroups.Ground)]
    public const string ThemeHiddenUnderAnother = "SK15";

    /// <summary>An add overlaps a subtract in the courses both cover, where the add is drawn after the subtract or
    /// on another layer. A subtract on another layer counts where its layer holds ground.</summary>
    /// <remarks>Either change the <c>floor</c> of the shape that fills the hole until it is at least the top of the
    /// subtract, or change the subtract until it no longer overlaps the shape.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain, Name = "drawn over a subtract", Group = CriteriaGroups.Ground)]
    public const string DrawnOverSubtraction = "SK13";

    /// <summary>A thing whose layers seat on the ground has no ground under any of its columns.</summary>
    /// <remarks>Either add a shape to <c>shapes</c> that holds ground under the thing, or set the <c>seat</c> of
    /// its layers to <c>null</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Terrain)]
    public const string SeatedOnNothing = "SK16";

    /// <summary>A shape on a layer with groups has no group that lists it, in a layout with symmetry.</summary>
    /// <remarks>Either add the shape to the <c>shapeIds</c> of the group whose ground it is part of, or delete the
    /// shape from <c>shapes</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain)]
    public const string ShapeInNoGroup = "SK17";

    /// <summary>A thing drawn out of layers overlaps a structure or a building in at least 1 shared course.</summary>
    /// <remarks>Either change the <c>base_y</c> of the layers of the thing until it is at least the top of the
    /// structure, or move the marker in <c>placements</c> or the prop in <c>dressing.props</c> it stands
    /// on.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Structure, RuleConcern.Feature,
        Name = "thing inside a building", Group = CriteriaGroups.Pieces)]
    public const string ThingInBuilt = "SK18";

    /// <summary>A prop names a recipe that the sketch does not have.</summary>
    /// <remarks>Either add the recipe to <c>dressing.styles</c> under the name the prop gives, or change the
    /// <c>style</c> of the prop to a name in <c>dressing.styles</c>.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Feature, Stops = RuleStop.Read,
        Name = "recipe not stated", Group = CriteriaGroups.Pieces, RefusesAt = [RuleMoments.List])]
    public const string RecipeNotStated = "SK19";

    /// <summary>The height a layer's ground starts at is less than that of the layer listed before it.</summary>
    /// <remarks>Either move the layer before the layer it starts below in <c>layers</c>, or change the
    /// <c>base_y</c> of the layer until it is at least the <c>base_y</c> of the layer before it.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain, Name = "stack out of order", Group = CriteriaGroups.Ground,
        Verdict = Verdicts.Report)]
    public const string StackOutOfOrder = "SK20";

    /// <summary>A point cut by a bend has no room on the side the bend asks for.</summary>
    /// <remarks>Either set the <c>wander</c> of the bend to at most the width of the narrowest neck or notch, or
    /// set the <c>step</c> of the bend to more than half the length of the edge.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Terrain, Name = "bend held back", Group = CriteriaGroups.Ground)]
    public const string BendHeldBack = "SK21";

    /// <summary>The number of anchor heights of a shape is not the number of its points, or a rectangle or ellipse
    /// states any, or the frames, sides, points or enclosure of a shape cannot be read.</summary>
    /// <remarks>Either set the <c>anchor_heights</c> of the shape to <c>null</c>, or change the shape to a polygon
    /// with as many <c>vertices</c> as <c>anchor_heights</c>. Set <c>frames</c>, <c>sides</c>, <c>points</c> or
    /// enclosure fields that cannot be read to <c>null</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Terrain, RuleConcern.World,
        Name = "heights or frames not read", Group = CriteriaGroups.Ground)]
    public const string PerVertexHeightUnread = "SK22";

    /// <summary>A shape with a theme has no column that has ground on all 8 sides, on its layer.</summary>
    /// <remarks>Either set the <c>theme</c> of the shape to <c>null</c> and its <c>material</c> to a block, or set
    /// the <c>rim.enabled</c> of the theme in <c>themes</c> to <c>false</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Terrain, RuleConcern.World,
        Name = "theme shows only its edge", Group = CriteriaGroups.Ground)]
    public const string ThemeShowsOnlyItsEdge = "SK23";

    /// <summary>A shape states a theme, and it also states a material.</summary>
    /// <remarks>Either set the <c>theme</c> of the shape to <c>null</c>, or set the <c>material</c> of the shape to
    /// <c>null</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain, Stops = RuleStop.Read,
        Name = "paint stated twice", Group = CriteriaGroups.Ground, RefusesAt = [RuleMoments.List])]
    public const string PaintStatedTwice = "SK24";

    /// <summary>An island that stands at several surfaces has more than 1 theme or material across its
    /// shapes.</summary>
    /// <remarks>Either set the <c>theme</c> of each shape of the island to one theme, or split the island in
    /// <c>shapes</c> with a notch through it.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain, RuleConcern.Theme,
        Name = "plateaus painted apart", Group = CriteriaGroups.Ground, Verdict = Verdicts.Report)]
    public const string PlateausPaintedApart = "SK27";

    /// <summary>The flat entry plate past a flight's outer end stands lower than ground a shape laid, and the build cuts
    /// that ground down to it.</summary>
    /// <remarks>Either move the shape clear of the flat past the flight's last tread, the entry's width and its
    /// <c>place</c> long, or change the entry's <c>rise</c> until its last tread stands at the shape's top.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain, Name = "entry plate cuts a shape", Group = CriteriaGroups.Ground)]
    public const string PlaceCutsShape = "SK33";

    /// <summary>A layer names a thing that <c>things</c> does not have.</summary>
    /// <remarks>Either add the thing to <c>things</c> with the id the layer names, or set the <c>thing</c> of the
    /// layer to <c>null</c>.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Structure, Stops = RuleStop.Read,
        Name = "thing not stated", Group = CriteriaGroups.Pieces, RefusesAt = [RuleMoments.List])]
    public const string ThingNotStated = "SK35";

    /// <summary>A layout states more than 1 thing with the same id, or a thing with no id.</summary>
    /// <remarks>Change the <c>id</c> of each duplicate thing in <c>things</c> to one that no other thing
    /// has.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Structure, Stops = RuleStop.Read,
        Name = "thing id twice", Group = CriteriaGroups.Pieces, RefusesAt = [RuleMoments.List])]
    public const string ThingIdTwice = "SK36";

    /// <summary>A thing states a kind that is not structure, prop or object.</summary>
    /// <remarks>Set the <c>kind</c> of the thing in <c>things</c> to structure, prop or object.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Structure, Stops = RuleStop.Read,
        Name = "unknown thing kind", Group = CriteriaGroups.Pieces, RefusesAt = [RuleMoments.List])]
    public const string ThingKindUnknown = "SK37";

    /// <summary>A shape states both <c>override</c> and a <c>height_mode</c> of raise, sink or drape.</summary>
    /// <remarks>Either set the <c>override</c> of the shape to <c>false</c>, or set its <c>height_mode</c> to
    /// level with a <c>height</c> counted from the world's floor.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Terrain, Stops = RuleStop.Read,
        Name = "override with a measured height", Group = CriteriaGroups.Ground, RefusesAt = [RuleMoments.List])]
    public const string OverrideMeasuresCleared = "SK38";

    /// <summary>The centre of the symmetry puts a copy where it is not on whole blocks.</summary>
    /// <remarks>Either set both <c>centerX</c> and <c>centerZ</c> of the game settings' <c>symmetry</c> to whole
    /// numbers or both to halves, or set its <c>mode</c> to rot_180, mirror_x or mirror_z.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board, Stops = RuleStop.Read,
        Name = "centre splits blocks", Group = CriteriaGroups.Ground, RefusesAt = [RuleMoments.List])]
    public const string CentreSplitsBlocks = "SK39";

    /// <summary>A polygon or rectangle has no area.</summary>
    /// <remarks>Either change the shape until it encloses an area, or delete the shape from
    /// <c>shapes</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Board, RuleConcern.Terrain,
        Name = "shape without area", Group = CriteriaGroups.Ground)]
    public const string DrawsNoArea = "SK31";

    /// <summary>A modifier raises the floor of a hall until less than 3 blocks lie between the floor and the
    /// roof.</summary>
    /// <remarks>Either set the <c>rise</c> or <c>top</c> of the modifier to lift the floor by at most the
    /// <c>clearance</c> less 3, or set the <c>clearance</c> of the hall's shape to more.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Terrain, RuleConcern.World, Stops = RuleStop.Read,
        Name = "floor too near the roof", Group = CriteriaGroups.Ground, RefusesAt = [RuleMoments.List])]
    public const string FloorNearsRoof = "SK41";
}
