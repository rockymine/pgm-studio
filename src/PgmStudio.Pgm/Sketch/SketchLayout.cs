using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using PgmStudio.Geom;
using PgmStudio.Geom.Relief;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Sketch;

/// <summary>
/// The sketch layout wire model — the authoring blob (<c>{setup, layers:[{id, name, base_y,
/// layout:{shapes, groups}}]}</c>) shared by
/// the rasterizer that reads it and the generators that write it. camelCase by default (Web options);
/// snake_case and reserved-word fields carry an explicit name. Kept as the single definition so a
/// generated layout and a hand-drawn one parse through exactly the same shape.
/// </summary>
public sealed class SketchLayout
{
    /// <summary>The board-wide settings the shapes are drawn against: the symmetry the author draws through,
    /// its centre, and the chunk grid.</summary>
    [JsonPropertyName("setup")]  public SketchSetup? Setup { get; set; }

    /// <summary>The drawing, as ordered layers of shapes. Later layers are drawn over earlier ones, and a
    /// shape's operation says whether it adds ground or takes it away. A flat board is a stack of one — the
    /// ground is a layer like any other, which is what <see cref="Stack"/> reads.</summary>
    [JsonPropertyName("layers")] public List<SketchLayer>? Layers { get; set; }

    /// <summary>The things the drawing holds that are not ground: each a structure, a prop or a schematic with an
    /// id, which every layer drawing a slice of it names (<see cref="SketchLayer.Thing"/>). A thing the build
    /// derives, an enclosure, is never stated here.</summary>
    [JsonPropertyName("things"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SketchThing>? Things { get; set; }

    /// <summary>The terrain themes this map paints with, id → the theme JSON the painter deserializes. Held
    /// as snapshots rather than library ids, so editing a library row never repaints a shipped map. Absent on
    /// a sketch that never picked one, which paints unthemed stone.</summary>
    [JsonPropertyName("themes")]   public Dictionary<string, JsonElement>? Themes { get; set; }

    /// <summary>Which library row each of <see cref="Themes"/> was copied from, id → row id. A theme authored
    /// on the board has no entry, and neither has one whose row has since been forgotten.
    ///
    /// <para><b>It is what makes a snapshot answerable about the row behind it.</b> A copy is matched back to
    /// its row by this and never by its name, so a theme renamed on the board or in the library is still the
    /// one theme — copying it in again replaces the snapshot it made rather than growing a second — and
    /// whether the snapshot is behind the row is answered by reading that row and comparing.</para></summary>
    [JsonPropertyName("themeSources")] public Dictionary<string, long>? ThemeSources { get; set; }

    /// <summary>Which of <see cref="Themes"/> covers every cell no shape's own theme scope claims.</summary>
    [JsonPropertyName("mapTheme")] public string? MapTheme { get; set; }

    /// <summary>The finish of the map's stamped rooms: one style for every wool room and one for every spawn
    /// room. Map-wide on purpose — a shell that differed between teams would be a sightline that differed
    /// between teams. Snapshots, like the themes. Absent stamps the bedrock boxes.</summary>
    [JsonPropertyName("roomStyles")] public SketchRoomStyles? RoomStyles { get; set; }

    /// <summary>What the author put on the map — paths, trees, boulders, areas of cover — each carrying its
    /// own position and its own knobs. A prop is stored as the placement itself rather than as a named recipe,
    /// which is what separates it from a theme. Absent dresses nothing.
    /// <para>A <c>Minecraft.Dressing.DressingDoc</c>, carried as raw JSON because this project does not reach
    /// that type; the published schema names it.</para></summary>
    [JsonPropertyName("dressing")] public JsonElement? Dressing { get; set; }

    /// <summary>Which biome each chunk of the exported world carries — the byte a client reads to tint grass,
    /// leaves and water. Map-wide and answered per chunk, because a biome's tint is blended across a radius
    /// and a region drawn to a finer edge never reaches its own colour there. Absent is plains everywhere,
    /// which is what every board already exported as.
    /// <para>A <c>Minecraft.Painting.BiomeField</c>, carried as raw JSON for the reason <see cref="Dressing"/>
    /// is; the published schema names it, and the export reads it through <c>BiomeScope</c>.</para></summary>
    [JsonPropertyName("biome")] public JsonElement? Biome { get; set; }

    /// <summary>Which library row <see cref="Biome"/> was copied from, or absent for a board whose field came
    /// from none — one written over HTTP, or none at all. The field itself is the snapshot the export reads;
    /// this only says which row it came from, so the phase that picked it can show which one is held. It is
    /// the note a copied theme carries in <see cref="ThemeSources"/>, for one field rather than a registry.</summary>
    [JsonPropertyName("biomeSource")] public long? BiomeSource { get; set; }

    /// <summary>The board's paint rules, in the order they are read: a material laid over a column's top courses
    /// where its slope, its y, noise or nearness to a modifier say so, the first rule a column meets winning over
    /// its theme (<see cref="SketchPaintRuleJson"/>). Absent, every column paints its theme.</summary>
    [JsonPropertyName("paint")] public List<SketchPaintRuleJson>? Paint { get; set; }

    /// <summary>The terraform operations run over the built ground, in the order they run
    /// (<see cref="SketchModifierJson"/>).</summary>
    [JsonPropertyName("modifiers")] public List<SketchModifierJson>? Modifiers { get; set; }

    /// <summary>How many of the ground's fixes run (<see cref="GroundFixes"/>): the word a stage cut writes to stop
    /// the ground before a fix (<see cref="SketchSteps.Through(string, string)"/>). Absent runs every fix.</summary>
    [JsonPropertyName("fixes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Fixes { get; set; }

    /// <summary>What the layout states about the ground under each play room, by the id of the shape the room
    /// is drawn as (<see cref="RoomGround"/>). The rooms themselves are the intent's, drawn in by
    /// <see cref="RoomShapes.Project"/>; absent, every room holds its own ground against the modifiers.</summary>
    [JsonPropertyName("rooms")] public Dictionary<string, RoomGround>? Rooms { get; set; }

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static SketchLayout? Parse(string json) => JsonSerializer.Deserialize<SketchLayout>(json, Json);

    /// <summary>What a body states as a layout, or null where it states none. A body that will not read as
    /// one is the request's own fault (<c>RQ1</c>), answered where the body is read — so a reader only
    /// asking what the board says takes it this way, and <see cref="Parse"/> stays the read that raises.</summary>
    public static SketchLayout? Stated(string json)
    {
        try { return Parse(json); }
        catch (JsonException) { return null; }
    }

    /// <summary>The keys that hold a map's finish rather than its shape: the terrain-theme registry, where
    /// each of its themes was copied from and the map default, the two bound room shells, every placed prop,
    /// the biome the ground is tinted by, and the paint rules. A plan states where the ground is and nothing about
    /// how it looks, so a layout compiled from one carries none of them.</summary>
    public static readonly string[] FinishKeys =
        ["themes", "themeSources", "mapTheme", "roomStyles", "dressing", "biome", "biomeSource", "paint"];

    /// <summary>The layers a document draws, in draw order — the one place the stack is read, so a gate, a
    /// rasterizer and a theme scope cannot disagree about which shapes a document holds. A document stating
    /// none draws nothing, which is not the same as a document stating an empty layer.
    ///
    /// <para>A layer that named itself keeps its id; one that did not is given its position, so every segment
    /// a rasterize produces can say which layer drew it. Naming here rather than at each reader is what keeps
    /// two readers from inventing different ids for the same unnamed layer.</para></summary>
    public static IReadOnlyList<SketchLayer> Stack(SketchLayout? state)
    {
        if (state?.Layers is not { Count: > 0 } layers) return [];
        for (var i = 0; i < layers.Count; i++)
            if (layers[i].Id is not { Length: > 0 }) layers[i].Id = $"layer{i}";
        return layers;
    }

    /// <summary>The mode a document's mirroring groups are fanned by: its setup's, or the setup's own default
    /// where it states no setup — so every reader of the orbit fans a setup-less document the same way.</summary>
    public static string MirrorModeOf(SketchLayout? state) => state?.Setup?.MirrorMode ?? new SketchSetup().MirrorMode;

    /// <summary>Every group id a layout names, across all its layers.</summary>
    public static IEnumerable<string> GroupIds(SketchLayout? state)
    {
        foreach (var layer in Stack(state))
            foreach (var group in layer.Groups)
                if (group.Id is { Length: > 0 } id) yield return id;
    }

}

/// <summary>
/// The two room-style snapshots a map binds: the shell every wool structure is stamped with, and the one every
/// spawn is. Held as raw JSON because a layout cannot know the stamper's model — the same reason a theme rides
/// here as a <see cref="JsonElement"/> — and read back by the export's scope.
///
/// <para>Each answers in one of <b>three</b> states, which is why these are bare <see cref="JsonElement"/>s
/// rather than nullable ones: an <b>object</b> is the bound style; <b>absent</b> is a sketch that never picked
/// one, which stamps that kind's bedrock box; and an explicit <b>null</b> is no building at all — a pad on
/// open ground, which the stampers have always accepted and nothing could ask them for. A nullable property
/// collapses the last two into one, and the collapse is not harmless: loading a map that bound nothing and
/// saving it again would write the null and turn every one of its rooms into open ground.</para>
/// </summary>
public sealed class SketchRoomStyles
{
    /// <summary>The style every wool room is stamped in, as the stamper's own JSON. A snapshot rather than a
    /// library id, so editing a library row never rebuilds a shipped map's rooms.</summary>
    [JsonPropertyName("wool"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public JsonElement Wool { get; set; }

    /// <summary>The style every spawn room is stamped in, likewise snapshotted.</summary>
    [JsonPropertyName("spawn"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public JsonElement Spawn { get; set; }

    /// <summary>The JSON literal <c>null</c>, as this type spells "no building".</summary>
    public static JsonElement Open { get; } = JsonDocument.Parse("null").RootElement;
}

/// <summary>One layer of the drawing: the shapes on it, and the height its ground starts at. The 2-D editor
/// authors one layer at a time and the rasterizer stacks them, so a cell's column is the layer's
/// <c>[floor, top]</c> shifted by <c>base_y</c>.</summary>
public sealed class SketchLayer
{
    /// <summary>The id and name a compiled plan's single layer takes. A flat board is a stack of one, and
    /// that one is the ground — so the words are stated here rather than spelled at each site that makes
    /// one.</summary>
    public const string GroundId = "ground";
    public const string GroundName = "Ground";

    /// <summary>The single layer a flat board is — the ground, at <c>base_y</c> 0, holding these shapes and
    /// the groups they group into. Every producer of an unstacked document goes through this, so a board
    /// drawn by the plan compiler, the group simplifier and the catalogue grid all state their one layer
    /// the same way.</summary>
    public static SketchLayer Ground(List<SketchShape>? shapes = null, List<SketchGroup>? groups = null) =>
        new()
        {
            Id = GroundId,
            Name = GroundName,
            BaseY = 0,
            Layout = new SketchShapes { Shapes = shapes ?? [], Groups = groups ?? [] },
        };

    /// <summary>What the rest of the document names the layer by.</summary>
    [JsonPropertyName("id")]     public string? Id { get; set; }

    /// <summary>What the layer is called on screen.</summary>
    [JsonPropertyName("name")]   public string? Name { get; set; }

    /// <summary>The height this layer's ground starts at, in blocks.</summary>
    [JsonPropertyName("base_y")] public double BaseY { get; set; }

    /// <summary>The thing this layer draws a slice of, by its id in <see cref="SketchLayout.Things"/>. Absent, the
    /// layer is ground, the stacking model every rule below is written for. A layer naming a thing stands on the
    /// ground rather than being it: it is out of the walks and the stacking rules, and every layer naming one
    /// thing is seated, addressed and moved together, because one balloon is eight layers.</summary>
    [JsonPropertyName("thing"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Thing { get; set; }

    /// <summary>How the layer's floors meet the ground: absent, every shape's <c>floor</c> is the absolute
    /// height it states; <c>ground</c> takes the whole layer down onto the lowest solid column under its own
    /// footprint, so a thing settles into a slope instead of floating over it or being buried by
    /// it.</summary>
    [JsonPropertyName("seat")]   public string? Seat { get; set; }

    /// <summary>The rock hanging under this layer's ground: absent, every column is the flat slab its shapes
    /// state; stated, each column's floor is lowered to an underside that tapers in from the rim
    /// (<see cref="UndersideSpec"/>), and rests on the terrain below where less than
    /// <see cref="PgmStudio.Geom.Relief.Underside.Clear"/> blocks would stand clear of it. One layer is one landmass, so the underside
    /// is the layer's and not a shape's: two shapes of a layer that touch hang as one island.</summary>
    [JsonPropertyName("underside")] public UndersideSpec? Underside { get; set; }

    /// <summary>Whether this layer draws a slice of a thing rather than terrain.</summary>
    [JsonIgnore] public bool OfThing => Thing is { Length: > 0 };

    /// <summary>What this layer is seated and addressed as: its thing, or itself where it names none.</summary>
    [JsonIgnore] public string Whole => OfThing ? Thing! : Id!;

    /// <summary>Whether this layer's floors are taken from the ground under it.</summary>
    [JsonIgnore] public bool SeatsOnGround => string.Equals(Seat, GroundSeat, StringComparison.OrdinalIgnoreCase);

    /// <summary>The word <see cref="Seat"/> takes.</summary>
    public const string GroundSeat = "ground";

    /// <summary>The shapes drawn on it, and the groups they group into.</summary>
    [JsonPropertyName("layout")] public SketchShapes? Layout { get; set; }

    /// <summary>The shapes on this layer — empty where it states none, so a caller walking a stack never
    /// branches on a layer that was left blank.</summary>
    [JsonIgnore] public List<SketchShape> Shapes => Layout?.Shapes ?? [];

    /// <summary>The groups this layer's shapes group into, empty where it states none.</summary>
    [JsonIgnore] public List<SketchGroup> Groups => Layout?.Groups ?? [];
}

/// <summary>One thing a sketch draws out of layers: its id, which each of its layers names, and what kind of thing
/// it is (<see cref="ThingKinds"/>).</summary>
public sealed class SketchThing
{
    /// <summary>What its layers, its provenance and its stages name it by.</summary>
    [JsonPropertyName("id")]   public string? Id { get; set; }

    /// <summary>A structure, a prop or a schematic.</summary>
    [JsonPropertyName("kind"), WordSet(typeof(ThingKinds))]
    public string? Kind { get; set; }

    /// <summary>What the thing is called on screen. Absent is its id.</summary>
    [JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }
}

/// <summary>The mirror mode + centre that fan a mirroring group's shapes onto their orbit images, plus the
/// optional working bounds the editor frames the canvas to (hand-drawn sketches carry it; the rasterizer
/// ignores it and reads only the centre + mode).</summary>
public sealed class SketchSetup
{
    /// <summary>How a mirroring group's shapes are fanned onto their orbit images — <c>rot_180</c>,
    /// <c>rot_90</c>, <c>mirror_x</c>, <c>mirror_z</c>, or <c>none</c>.</summary>
    [JsonPropertyName("mirror_mode")] public string MirrorMode { get; set; } = "rot_180";

    /// <summary>The point they are fanned about.</summary>
    [JsonPropertyName("center")]      public SketchCenter? Center { get; set; }

    /// <summary>The editor's working bounds.</summary>
    [JsonPropertyName("bbox")]        public SketchBbox? Bbox { get; set; }

    /// <summary>The symmetry the board is drawn through, as an intent states one, or null for a board with
    /// none.</summary>
    [JsonIgnore]
    public SymmetryIntent? Board => Symmetry.Order(MirrorMode) > 1
        ? new SymmetryIntent { Mode = MirrorMode, CenterX = Center?.Cx ?? 0, CenterZ = Center?.Cz ?? 0 }
        : null;
}

/// <summary>The point a drawing folds about. Half-integers are ordinary: a fold between two blocks sits on
/// the seam rather than on either.</summary>
public sealed class SketchCenter
{
    /// <summary>Where it folds, east–west.</summary>
    [JsonPropertyName("cx")] public double Cx { get; set; }

    /// <summary>Where it folds, north–south.</summary>
    [JsonPropertyName("cz")] public double Cz { get; set; }
}

/// <summary>The editor's working bounds — the square the canvas fits to on open.</summary>
public sealed class SketchBbox
{
    /// <summary>Its west edge, in blocks.</summary>
    [JsonPropertyName("min_x")] public double MinX { get; set; }

    /// <summary>Its east edge.</summary>
    [JsonPropertyName("max_x")] public double MaxX { get; set; }

    /// <summary>Its north edge.</summary>
    [JsonPropertyName("min_z")] public double MinZ { get; set; }

    /// <summary>Its south edge.</summary>
    [JsonPropertyName("max_z")] public double MaxZ { get; set; }
}

/// <summary>What one layer holds: the shapes drawn on it, and how they group into landmasses.</summary>
public sealed class SketchShapes
{
    /// <summary>Every shape on the layer, in draw order — a later shape is drawn over an earlier one.</summary>
    [JsonPropertyName("shapes")]  public List<SketchShape> Shapes { get; set; } = [];

    /// <summary>The landmasses those shapes group into.</summary>
    [JsonPropertyName("groups")] public List<SketchGroup> Groups { get; set; } = [];
}

/// <summary>Groups shapes into a landmass and records whether the group is copied onto the mirror.</summary>
public sealed class SketchGroup
{
    /// <summary>What the rest of the document names the group by.</summary>
    [JsonPropertyName("id")]       public string? Id { get; set; }

    /// <summary>What the group is called on screen.</summary>
    [JsonPropertyName("name")]     public string? Name { get; set; }

    /// <summary>Whether the group is copied onto its orbit images. An on-axis neutral group sets it false,
    /// so it is not doubled onto itself.</summary>
    [JsonPropertyName("mirrors")]  public bool Mirrors { get; set; } = true;

    /// <summary>The shapes that make it up, by id.</summary>
    [JsonPropertyName("shapeIds")] public List<string> ShapeIds { get; set; } = [];
}

/// <summary>Bézier control points for a polygon edge (the segment leaving / arriving at a vertex).</summary>
public sealed class SketchControl
{
    /// <summary>The handle on the segment arriving at the vertex, as an <c>[x, z]</c> offset from it.</summary>
    [JsonPropertyName("in")]  public double[]? In { get; set; }

    /// <summary>The handle on the segment leaving it.</summary>
    [JsonPropertyName("out")] public double[]? Out { get; set; }
}

/// <summary>Which sides of a polyline are lofted, named as the line is drawn from its first point to its
/// last.</summary>
public sealed class SketchSides
{
    /// <summary>The side on the left of the line. Absent, that side is not lofted.</summary>
    [JsonPropertyName("left"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SketchSide? Left { get; set; }

    /// <summary>The side on the right of the line. Absent, that side is not lofted.</summary>
    [JsonPropertyName("right"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SketchSide? Right { get; set; }
}

/// <summary>One lofted side of a polyline: how far out from the line's edge its ground reaches and how far it
/// rises over the line, each a range the build draws from at every station.</summary>
public sealed class SketchSide
{
    /// <summary>How far out from the line's edge the far points lie, as <c>[least, most]</c> blocks.</summary>
    [JsonPropertyName("setback")] public double[]? Setback { get; set; }

    /// <summary>How far the far points stand over the line, as <c>[least, most]</c> courses; negative
    /// falls.</summary>
    [JsonPropertyName("rise")] public double[]? Rise { get; set; }

    /// <summary>Whether neighbouring far points may differ by 1.6 a block of the distance between them, where
    /// an ordinary side holds them to 0.8.</summary>
    [JsonPropertyName("dramatic"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Dramatic { get; set; }

    /// <summary>Whether a frame may carry one shelf between the line's edge and its far point, so a section
    /// across the side has three points where it has two without. Which stations carry one, and where on the
    /// frame it lies, is drawn.</summary>
    [JsonPropertyName("shelf"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Shelf { get; set; }
}

/// <summary>One shape: a rectangle / circle / polygon (or lasso) with its set-algebra role.</summary>
public sealed class SketchShape
{
    /// <summary>What the group lists and the theme scope names this shape by.</summary>
    [JsonPropertyName("id")]        public string Id { get; set; } = "";

    /// <summary>What it is: <c>rectangle</c>, <c>circle</c>, <c>polygon</c>, <c>lasso</c>, <c>polyline</c>, or a
    /// solid — <c>box</c>, <c>wedge</c>, <c>cylinder</c>, <c>sphere</c>, <c>torus</c>, <c>arch</c> — which says
    /// which of the numbers below it carries.</summary>
    [WordSet(typeof(ShapeKinds))]
    [JsonPropertyName("type")]      public string Type { get; set; } = "";

    /// <summary>Whether it adds ground, takes it away or is the floor of an underground section: <c>add</c>,
    /// <c>subtract</c> or <c>enclose</c>.</summary>
    [WordSet(typeof(ShapeOperations))]
    [JsonPropertyName("operation")] public string Operation { get; set; } = ShapeOperations.Add;

    /// <summary>Whether it overrides the shapes under it rather than combining with them.</summary>
    [JsonPropertyName("override")]  public bool Override { get; set; }

    /// <summary>Whether the columns it covers are ground the dressing pass must leave alone. A shape drawn to
    /// <em>be</em> something — a town wall, a crop bed, a well's rim, a flight of stairs — is terrain by
    /// construction and indistinguishable from the ground beside it by material or by layer, so a road
    /// repaints its top course and a channel cuts it down to the water line. Marking it keeps every prop off
    /// its columns exactly (no margin, so a road still runs to a gate), and a prop that lands there is
    /// <c>DR-KEEP</c>.</summary>
    [JsonPropertyName("keepClear")] public bool KeepClear { get; set; }

    /// <summary>A rectangle's west edge, in blocks.</summary>
    [JsonPropertyName("min_x")] public double? MinX { get; set; }

    /// <summary>A rectangle's north edge.</summary>
    [JsonPropertyName("min_z")] public double? MinZ { get; set; }

    /// <summary>A rectangle's east edge.</summary>
    [JsonPropertyName("max_x")] public double? MaxX { get; set; }

    /// <summary>A rectangle's south edge.</summary>
    [JsonPropertyName("max_z")] public double? MaxZ { get; set; }

    /// <summary>A circle's centre, east–west.</summary>
    [JsonPropertyName("center_x")] public double? CenterX { get; set; }

    /// <summary>A circle's centre, north–south.</summary>
    [JsonPropertyName("center_z")] public double? CenterZ { get; set; }

    /// <summary>A circle's radius, or a path's half-width.</summary>
    [JsonPropertyName("radius")]   public double? Radius { get; set; }

    /// <summary>A polygon's or lasso's outline as <c>[x, z]</c> pairs — or, for a path, its open centreline,
    /// which is the one shape not stored as its own outline.</summary>
    [JsonPropertyName("vertices")] public double[][]? Vertices { get; set; }

    /// <summary>Bézier handles per polygon edge, keyed by the vertex the edge leaves. Absent leaves every
    /// edge straight.</summary>
    [JsonPropertyName("controls")] public Dictionary<string, SketchControl>? Controls { get; set; }

    // A path is the one shape not stored as its own outline: Vertices are an OPEN centerline and Radius its
    // half-width, and the band those imply is derived wherever a ring is wanted. That keeps it editable as
    // the line it was drawn as while every consumer below still sees a ring.
    /// <summary>How a path's two long edges are drawn — <c>solid</c> holds one width the whole way,
    /// <c>rough</c> lets it wander so the outline reads organic, <c>tapered</c> runs it fat in the middle and
    /// thin at the ends. Absent is solid.</summary>
    [JsonPropertyName("stroke_edge")] public string? StrokeEdge { get; set; }

    /// <summary>The noise row a rough edge reads, so a path's wander is identical on every export until the
    /// author rerolls it.</summary>
    [JsonPropertyName("stroke_seed")] public uint? StrokeSeed { get; set; }

    // Height. Floor = the shape's elevation (where its base sits), Height = its thickness: the column
    // spans [Floor, Floor + Height]. For a polygon/lasso whose AnchorHeights line up with its Vertices,
    // the thickness varies per vertex (TIN-interpolated across the footprint). All optional; absent = the
    // flat one-block Y=0 behaviour.
    /// <summary>How this shape's top is decided. Absent, the shape is ordinary ground, its top the height
    /// it states, and the modifier stack shapes it — which is what a shape drawn to make a landmass wants.
    /// The words are for a shape that is meant to stand OUT of the ground rather than be part of it, and the
    /// modifiers leave its columns out:
    /// <c>level</c> cuts a flat top at an absolute height (a mesa, whose faces are cliffs), <c>raise</c> holds
    /// it a fixed amount above the middle of the ground under it (a monolith or a plinth, which keeps its
    /// prominence wherever it is dragged), <c>sink</c> the same downward (a quarry, a sunken arena), and
    /// <c>drape</c> holds it that amount above the ground at every cell (a field wall or a hedge laid over the
    /// hillside).</summary>
    [WordSet(typeof(HeightModes))]
    [JsonPropertyName("height_mode")]    public string? HeightMode { get; set; }

    /// <summary>How far in from its own outline an erected shape eases back into the ground it meets, in
    /// blocks. Zero is a sheer face — right for a plinth or a monolith, which is a built thing standing on the
    /// ground, and wrong for a landform: an unskirted mesa drops its whole height in one cell. A few blocks
    /// sits it IN the terrain instead of on it.</summary>
    [JsonPropertyName("skirt")]          public int? Skirt { get; set; }

    /// <summary>Whether the modifier stack leaves this shape's ground alone. <c>hold</c> keeps its columns at
    /// the top the shape states — a city, a keep, a walled compound, whose floor is not terrain and is themed as
    /// a unit — and the ground round it is shaped up to its edge. Absent, the shape is part of the ground and
    /// the modifiers shape it (<see cref="ReliefScopes"/>).
    /// <para>A shape that declares a <see cref="HeightMode"/> is held whatever this says, and a shape stating
    /// <see cref="Points"/> is held only where it says <c>hold</c>.</para></summary>
    [JsonPropertyName("relief_scope")]   public string? ReliefScope { get; set; }

    /// <summary>The shape's thickness: its column spans <c>[floor, floor + height]</c>. Absent is the
    /// flat one-block behaviour at y=0.</summary>
    [JsonPropertyName("height")]    public double? Height { get; set; }

    /// <summary>A thickness per vertex, for a polygon or lasso whose count lines up with its
    /// <see cref="Vertices"/> — interpolated across the footprint, so the top varies rather than sitting
    /// flat.</summary>
    [JsonPropertyName("anchor_heights")] public double[]? AnchorHeights { get; set; }

    /// <summary>Where the shape's base sits, in blocks.</summary>
    [JsonPropertyName("floor")]          public double? Floor { get; set; }

    /// <summary>Further frames the shape's surface is lofted through, in order, each a list of
    /// <c>[x, z, height]</c> points with the height a thickness over <see cref="Floor"/> as
    /// <see cref="AnchorHeights"/> is. The shape's own points with their heights are the first frame. A
    /// polygon's and a lasso's frames are closed rings and a polyline's are open lines. A shape stating any
    /// stands as one stating <c>height_mode: level</c> does unless it states another word, covers its own
    /// outline, and has the loft's surface for its top.</summary>
    [JsonPropertyName("frames"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double[][][]? Frames { get; set; }

    /// <summary>The sides of a polyline the build lofts ground out from. The frames are derived, from the line's
    /// edge at the line's own height, and the columns they raise are part of the shape's stage. A polyline
    /// stating any stands as one stating <c>height_mode: level</c> does unless it states another word; its
    /// <see cref="StrokeSeed"/> is the row the derivation draws from.</summary>
    [JsonPropertyName("sides"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SketchSides? Sides { get; set; }

    /// <summary>The points a polygon's or a lasso's mesh is laid through, unordered, each
    /// <c>[x, z, height]</c> with the height a thickness over <see cref="Floor"/>. A shape stating any fills
    /// the ground of its outline that nothing else laid, after every other standing shape of its layer, and
    /// the modifier stack moves it unless it states <c>relief_scope: hold</c>.</summary>
    [JsonPropertyName("points"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double[][]? Points { get; set; }

    /// <summary>On a shape stating <c>operation: enclose</c>, how far the roof's floor stands over the highest
    /// top of the floor under it, in blocks, and 13 where none is stated: 13 or more raises the enclosure's roof,
    /// 3 to 12 sets the shape under a lower roof of its own.</summary>
    [JsonPropertyName("clearance"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Clearance { get; set; }

    /// <summary>On a shape stating <c>operation: enclose</c>, the least depth of ground over the roof's slab: 1
    /// or 2, and 2 where none is stated.</summary>
    [JsonPropertyName("cover"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Cover { get; set; }

    /// <summary>On a shape stating <c>operation: enclose</c>, the entries through the surround, each on one edge
    /// of the outline.</summary>
    [JsonPropertyName("entries"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SketchEntry>? Entries { get; set; }

    /// <summary>On a shape stating <c>operation: enclose</c>, outlines of void the enclosure adds to the void
    /// round its floor, each a ring of <c>[x, z]</c> points. The surround is grown round it, and past an entry's
    /// surround it is open to the sky.</summary>
    [JsonPropertyName("added_void"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double[][][]? AddedVoid { get; set; }

    /// <summary>On a shape stating <c>operation: enclose</c>, outlines where no void lies round the floor, each a
    /// ring of <c>[x, z]</c> points. An added void and an opening are void there all the same.</summary>
    [JsonPropertyName("no_void"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double[][][]? NoVoid { get; set; }

    /// <summary>On a shape stating <c>operation: enclose</c>, outlines of the ways through the surround toward
    /// the outside, each a ring of <c>[x, z]</c> points: void under the roof, lined at its sides, and open at its
    /// outer end.</summary>
    [JsonPropertyName("openings"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double[][][]? Openings { get; set; }

    /// <summary>On a shape stating <c>operation: enclose</c>, outlines of bedrock standing from the bottom to the
    /// roof, each a ring of <c>[x, z]</c> points: the core of a pillar between two openings.</summary>
    [JsonPropertyName("cores"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double[][][]? Cores { get; set; }

    /// <summary>On a shape stating <c>operation: enclose</c>, the last part of its enclosure the build lays, one
    /// of <see cref="Enclosure.Parts"/>. Absent, every part is laid. What a replay of the ground to one of an
    /// enclosure's stages states (<see cref="SketchSteps.Through(string, string)"/>).</summary>
    [JsonPropertyName("through"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Through { get; set; }

    /// <summary>On a symmetry image, what it holds of the drawn shape it is an image of. Never stored.</summary>
    internal ShapeImage? Image { get; init; }

    /// <summary>What this shape is, where it is not terrain the author drew but a play room — a spawn, a wool
    /// room or the building on one, drawn in from the intent by <see cref="RoomShapes.Project"/> and never
    /// stored. A shape carrying one is locked and contributes no terrain: the rasterizer skips it.</summary>
    [WordSet(typeof(StructuralRoles))]
    [JsonPropertyName("role")]       public string? Role { get; set; }

    /// <summary>The dye or team slug the labelled box is filled with.</summary>
    [JsonPropertyName("color")]      public string? Color { get; set; }

    /// <summary>Whether a room shape's <see cref="Floor"/> and <see cref="Height"/> were stated by the
    /// author rather than given by whatever wrote the layout. Never set by the compiler.</summary>
    [JsonPropertyName("height_authored")] public bool? HeightAuthored { get; set; }

    /// <summary>Which sides of a structural room its doors stand on (<c>-z</c>, <c>+z</c>, <c>-x</c>,
    /// <c>+x</c>) — one for a spawn, one or more for a wool room, whose entries are every land seam and
    /// frontline edge the room presents. A room is a level rectangle and can never slope, so this says nothing
    /// about the room; it says which ground the room has to be level <em>with</em>, which is the ground a
    /// player crosses on the way in or out.</summary>
    [JsonPropertyName("doors")] public string[]? Doors { get; set; }

    // Terrain-paint theme override: the id (into SketchLayout.Themes) of the theme this
    // shape paints; null falls to the map default. The scope is the shape, so a reshape moves the paint. Group
    // and full-map assignment are UI conveniences that write this per member shape / the map default.
    /// <summary>The theme this shape paints with, by id into the layout's registry. Absent falls to the map
    /// default. The scope is the shape, so a reshape moves the paint.</summary>
    [JsonPropertyName("theme")]      public string? Theme { get; set; }

    // What the shape is MADE OF, as against what paints the ground it is part of. A theme is a
    // five-bucket recipe for terrain and its buckets are chosen per column by whether that column is an edge,
    // which is the right question for ground and the wrong one for an object: on a shape with no interior
    // column only the rim and the wall ever paint, so a two-block stilt themed like its platform comes out a
    // course of the rim material over the wall material and the theme's own surface is nowhere on it.
    /// <summary>One material this shape is made of, in place of a theme's buckets — a road, a rail, a stilt,
    /// a stair tread, a kerb: something drawn as terrain, walked on and stacked on like terrain, that is
    /// nonetheless one thing rather than ground with a top and a face. Stated as a
    /// <c>TerrainMaterial</c> — the same shape a theme's buckets take, so a solid, a pattern or a band stack
    /// all fit — and painted over the shape's whole span with no rim, no wall and no surface depth.
    ///
    /// <para>A layer naming a thing is out of the walks, out of the stacking rules and out of the ground
    /// everything rests on, which is right for a train or a statue and wrong for a stair, the way onto a storey.
    /// This says only what the shape is made of, and the two are independent.</para>
    ///
    /// <para>A shape stating both this and a <see cref="Theme"/> is refused (<c>SK24</c>): the two answer the
    /// same question and a document that states both says nothing about which was meant.</para></summary>
    [JsonPropertyName("material")]   public JsonElement? Material { get; set; }

    // The solids. A box and a wedge read a rectangle's bounds; a cylinder, a sphere and a torus a circle's
    // centre and radius; an arch a polyline's vertices and radius. Height is `floor` and `height`.
    /// <summary>Degrees a solid is turned about the vertical through its centre, clockwise as the canvas draws
    /// it: its width axis points <c>(cos turn, sin turn)</c> on the plan. Absent is none.</summary>
    [JsonPropertyName("turn")]  public double? Turn { get; set; }

    /// <summary>Degrees a solid is tilted about its own width axis, after <c>turn</c>: its depth end rises, so
    /// a box of tilt 45 is a ramp climbing along its depth and a torus of tilt 90 stands on its edge. Absent is
    /// upright.</summary>
    [JsonPropertyName("tilt")]  public double? Tilt { get; set; }

    /// <summary>Blocks a solid is bedded below its <c>floor</c>: its lowest point stands <c>floor − sunk</c>,
    /// so a sphere floored at the ground's top and sunk by 3 has three blocks of it under the surface.</summary>
    [JsonPropertyName("sunk")]  public double? Sunk { get; set; }

    /// <summary>A torus's tube radius, in blocks. The ring's outer edge is the shape's <c>radius</c>.</summary>
    [JsonPropertyName("tube")]  public double? Tube { get; set; }

    /// <summary>An arch's deck as <c>[crown, end]</c> or <c>[crown, end, power]</c>: the height, over the
    /// layer's base, of the walkable surface at the middle of the span and at its feet, eased by the power
    /// (1 is straight). Absent is a flat deck at <c>floor + height</c>.</summary>
    [JsonPropertyName("deck")]  public double[]? Deck { get; set; }

    /// <summary>The rock under an arch's deck as <c>[crown, end]</c> or <c>[crown, end, power]</c>, in blocks
    /// thick. Absent is <c>[4, 12, 1.5]</c>: thin at the crown and heavy at the feet.</summary>
    [JsonPropertyName("thick")] public double[]? Thick { get; set; }

    /// <summary>Blocks an arch's deck falls towards its two sides, as the square of the distance from the
    /// centreline over the half-width. Absent is a deck level across.</summary>
    [JsonPropertyName("camber")] public double? Camber { get; set; }
}

/// <summary>One entry of a shape stating <c>operation: enclose</c>: a way through the surround, on one edge of
/// the shape's outline and centred on it.</summary>
public sealed class SketchEntry
{
    /// <summary>The edge of the outline the entry opens on, counted from 0: edge <c>n</c> runs from vertex
    /// <c>n</c> to the vertex after it. The edge runs along x or along z.</summary>
    [JsonPropertyName("edge")] public int Edge { get; set; }

    /// <summary>How many blocks wide the entry is, across the way through it.</summary>
    [JsonPropertyName("width")] public int Width { get; set; }

    /// <summary>The height of the lip hanging from the roof across the entry: 2 or 3, and 3 where none is
    /// stated.</summary>
    [JsonPropertyName("lip"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Lip { get; set; }

    /// <summary>How many blocks the entry's flight bridges from the floor it leaves: over 0 where the flight
    /// climbs out of the enclosure, under 0 where it descends, never more than 7 either way. An entry stating
    /// none has a level passage and no flight.</summary>
    [JsonPropertyName("rise"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Rise { get; set; }

    /// <summary>How long the flat entry plate past the flight's outer end is, along the flight: 10 or more, and 10 where
    /// none is stated. Only an entry stating a <c>rise</c> has a flat entry plate.</summary>
    [JsonPropertyName("place"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Place { get; set; }

    /// <summary>The cheek walls beside a flight climbing more than a block: <c>angled</c>, falling a block a row and
    /// the form where none is stated; <c>level</c>; or <c>none</c> (<see cref="Enclosure.CheekForms"/>).</summary>
    [JsonPropertyName("cheeks"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Cheeks { get; set; }

    /// <summary>How many blocks a <c>level</c> cheek stands over the last tread: 1 or more. Absent, a level cheek
    /// stands level with the top of the roof's cover.</summary>
    [JsonPropertyName("cheek_height"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CheekHeight { get; set; }
}

/// <summary>What a symmetry image holds of the drawn shape it is an image of: the drawn shape's cells, each at
/// the cell the axis carries it to, and the drawn shape's thickness read at the point an image point came
/// from.</summary>
internal sealed record ShapeImage(Func<IEnumerable<(int X, int Z)>> Cells, Func<double, double, double> Thickness);
