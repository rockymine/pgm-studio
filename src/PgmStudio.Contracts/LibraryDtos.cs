
using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>One reusable terrain-paint style (GET /api/styles) — a named material recipe, as the save
/// request plus the row's id, which a theme binds it by, and its card picture. The preview is drawn through the
/// real painter, since a library is browsed by what its entries look like, and travels as an <c>&lt;img&gt;</c> of
/// <c>GET /api/cards/{name}</c>: a list draws nothing, and a browser asks only for the cards it shows.</summary>
/// <remarks><c>Seeded</c> says whether the seed folder states this row. A seeded row is rewritten on every start and
/// refuses an edit or a delete (<c>LB6</c>); it is changed by saving a copy.</remarks>
public sealed record StyleDto(long Id, string Name, string Kind, string Params, string Preview, bool Seeded = false)
    : StyleSaveRequest(Name, Kind, Params);

/// <summary>Create/update a style (POST /api/styles, PUT /api/styles/{id}).</summary>
/// <param name="Name">What the library lists it under. It is the author's word, not a key — two styles may
/// share one, and a theme binds a style by id.</param>
/// <param name="Kind">Which material this is, from <see cref="MaterialKind"/>. It decides which fields
/// <paramref name="Params"/> has to carry, and <c>GET /api/terrain/patterns</c> answers them per kind.</param>
/// <param name="Params">The serialized <c>TerrainMaterial</c> the painter reads, as JSON text rather than an
/// object: the material hierarchy is fourteen shapes deep and a wire type restating it would be a second
/// copy free to disagree with the deserializer. A body the painter cannot read is refused as
/// <c>HS1</c>.</param>
public record StyleSaveRequest(string Name, [property: WordSet(typeof(MaterialKind))] string Kind, string Params);

/// <summary>One row of the biome library (<c>GET /api/biome-patterns</c>), with the patch of ground it
/// tints — the same picture a style row carries, for the same reason: a name says which pattern it is and the
/// picture says what it looks like.</summary>
/// <param name="Id">The row number every later route names it by.</param>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Kind">Which field this is, from <see cref="BiomeKinds"/>.</param>
/// <param name="Params">The serialized <c>BiomeField</c>, as JSON text.</param>
/// <param name="Preview">A top-down patch of grass under the field, as the card every library row carries. Named
/// as every other library row names its picture, because the browse grid reads one field across every kind.</param>
/// <param name="Seeded">Whether the seed folder states this row. A seeded row is rewritten on every start and refuses an
/// edit or a delete (<c>LB6</c>); it is changed by saving a copy.</param>
public sealed record BiomePatternSummary(long Id, string Name, string Kind,
    string Params, string Preview, bool Seeded = false) : BiomePatternSaveRequest(Name, Kind, Params);

/// <summary>Create/update a biome pattern (POST /api/biome-patterns, PUT /api/biome-patterns/{id}).</summary>
/// <param name="Name">What the library lists it under — the author's word, not a key.</param>
/// <param name="Kind">Which field this is, from <see cref="BiomeKinds"/>. It decides which fields
/// <paramref name="Params"/> has to carry.</param>
/// <param name="Params">The serialized <c>BiomeField</c> the pass reads, as JSON text rather than an object,
/// for the reason a style's is: a wire type restating the hierarchy would be a second copy free to disagree
/// with the deserializer.</param>
public record BiomePatternSaveRequest(string Name,
    [property: WordSet(typeof(BiomeKinds))] string Kind, string Params);

/// <summary>One block filling a slot in place of a library pattern — a theme's bucket or a building's band.
/// A single block is not a pattern: it is named by its id and variant, which the block catalogue
/// (<c>GET /api/terrain/blocks</c>) already answers, so a slot holds it directly rather than through a row.</summary>
/// <param name="Id">The block id.</param>
/// <param name="Data">Its variant: a wood's species, a stone's kind, a clay's colour.</param>
/// <param name="Laid">Whether the block is laid along the run it sits in rather than standing — a log lying
/// with the wall or the roof, bark out, never end-on. Only a log has an axis to lay.</param>
public sealed record SlotBlockDto(int Id, int Data, bool Laid);

/// <summary>One bucket binding of a theme (<see cref="ThemeBuckets"/>): what fills it — one block, or a
/// library pattern — and the bucket's depth (rim/surface) and toggle. Binding neither keeps the built-in
/// material, and the binding carries only its depth and its toggle, which is how a theme says "no rim" without
/// first being made to choose a rim material.</summary>
/// <param name="Bucket">Which part of the ground this binding fills.</param>
/// <param name="StyleId">The pattern that fills it, or <c>0</c> where a block does or nothing does.</param>
/// <param name="Block">The block that fills it, or null where a pattern does or nothing does. A binding naming
/// both is refused.</param>
/// <param name="Depth">How many top courses the bucket claims, where it claims a configurable number: the
/// rim and the surface do, the wall's depth is the riser it finds, and the fill takes what is left.</param>
/// <param name="Enabled">Whether the bucket is painted at all.</param>
/// <param name="Soil">The surface's depth by slope, steepest last: a column takes the depth of the first entry its
/// slope is under, and none steeper than all of them. Absent, every column takes <paramref name="Depth"/>.</param>
public sealed record ThemeBucketDto(
    [property: WordSet(typeof(ThemeBuckets))] string Bucket, long StyleId, SlotBlockDto? Block, int Depth,
    bool Enabled, IReadOnlyList<SoilDepthDto>? Soil = null);

/// <summary>One step of a surface's soil: on ground under <paramref name="Below"/> degrees it lies
/// <paramref name="Depth"/> courses deep.</summary>
/// <param name="Below">The slope, in degrees, this depth holds under.</param>
/// <param name="Depth">How many courses of surface lie on such ground.</param>
public sealed record SoilDepthDto(int Below, int Depth);

/// <summary>One row in the theme library list (GET /api/themes), with the sample plateau the theme finishes —
/// the same reason <see cref="StyleDto.Preview"/> travels with a style.</summary>
/// <param name="Id">The row number every later route names it by.</param>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Preview">The card picture, drawn through the same code the export runs, so a library is
/// browsed by what its entries look like.</param>
public sealed record ThemeSummary(long Id, string Name, string Preview);

/// <summary>A full theme (GET /api/themes/{id}): the save request plus the row's id, since an answer that
/// restated the same fields would be one shape twice. The painter-ready JSON is served separately at
/// GET /api/themes/{id}/json (assembled through the styles). The id is the row number a sketch pulls it in
/// by; every other field is the save request's and is documented there.</summary>
/// <remarks><c>Seeded</c> says whether the seed folder states this row. A seeded row is rewritten on every start and
/// refuses an edit or a delete (<c>LB6</c>); it is changed by saving a copy.</remarks>
public sealed record ThemeDetail(
    long Id, string Name,
    bool BedrockRelative, int BedrockValue, string RimEdges, bool WallOnTerrainFaces,
    IReadOnlyList<ThemeBucketDto> Buckets, bool Seeded = false)
    : ThemeSaveRequest(Name, BedrockRelative, BedrockValue, RimEdges, WallOnTerrainFaces, Buckets);

/// <summary>Create or replace a theme built from existing styles (POST /api/themes, PUT /api/themes/{id}): the
/// knobs plus the bucket→style bindings.</summary>
/// <param name="Name">What the library lists it under.</param>
/// <param name="BedrockRelative">Whether <paramref name="BedrockValue"/> counts up from the world floor
/// rather than naming an absolute Y.</param>
/// <param name="BedrockValue">Where the bedrock plate sits — the depth the fill runs down to.</param>
/// <param name="RimEdges">Which edges the rim caps, from <see cref="RimEdgeModes"/>: only where the ground
/// borders void, wherever it falls away, or every plateau boundary.</param>
/// <param name="WallOnTerrainFaces">Whether a face between two plateaus is painted with the wall bucket. Off,
/// only a face against a structure is.</param>
/// <param name="Buckets">One binding per bucket the theme fills. A bucket left out keeps the built-in
/// material, and a binding naming style <c>0</c> carries only its depth and its toggle.</param>
public record ThemeSaveRequest(
    string Name,
    bool BedrockRelative, int BedrockValue,
    [property: WordSet(typeof(RimEdgeModes))] string RimEdges, bool WallOnTerrainFaces,
    IReadOnlyList<ThemeBucketDto> Buckets);

/// <summary>Import a whole theme JSON into the library (POST /api/themes/import): the painter's theme JSON is
/// decomposed into one style per bucket + a composed theme. The response id is the new theme.
///
/// <para><paramref name="Name"/> is optional and the endpoint names an unnamed import "Imported theme"; it is
/// declared nullable because that is what it is. A DTO that claims a field is required when the handler
/// happily defaults it is a claim <c>Api.Endpoints.RequiredFields</c> enforces, and the annotation
/// is the only thing that says which fields those are.</para></summary>
/// <param name="Name">What the imported theme is listed under. Absent means <c>Imported theme</c>.</param>
/// <param name="ThemeJson">The painter's own theme JSON, as text — the form <c>GET /api/themes/{id}/json</c>
/// answers, so a theme round-trips between studios through these two routes.</param>
public sealed record ThemeImportRequest(string? Name, string ThemeJson);

/// <summary>Both views of one material (POST /api/terrain/material-preview): <paramref name="Plan"/> is one
/// course seen from above — where a voronoi, a noise field and a wall run vary — and <paramref name="Section"/>
/// is one row of columns cut open downward, the axis a layer stack varies along.</summary>
/// <param name="Plan">One course seen from above — where a voronoi, a noise field and a wall run vary.</param>
/// <param name="Section">One row of columns cut open downward — the axis a layer stack varies along.</param>
public sealed record MaterialPreviewDto(string Plan, string Section);

/// <summary>A theme previewed (POST /api/terrain/theme-preview): <paramref name="Section"/> is a sample plateau
/// painted with the theme and cut open — the buckets in their geometry — and <paramref name="Buckets"/> holds one
/// top-down swatch per themeable bucket, keyed by <see cref="ThemeBuckets"/>.</summary>
/// <param name="Section">The finished plateau, cut open downward.</param>
/// <param name="Buckets">One picture per bucket, keyed by bucket, so a binding is judged on its own as well
/// as in the whole.</param>
public sealed record ThemePreviewDto(string Section, IReadOnlyDictionary<string, string> Buckets);


// ── room styles ───────────────────────────────────────────────────────────────
// A room style is composed the way a theme is — library styles bound to the parts of a thing — but a part takes
// an ordered *stack* of them rather than one, because that is what a shell's floor, wall and roof are.

/// <summary>One band of a room style's part: which <see cref="RoomParts"/> it belongs to, where it sits in
/// that part's stack (0 = the band nearest the part's own base), what it is laid in — one block, or a library
/// pattern — and how many courses it runs.</summary>
/// <param name="Part">Which part of the shell the band belongs to.</param>
/// <param name="Ordinal">Where it sits in that part's stack, 0 being the band nearest the part's own
/// base. Counting up from the base is what pins a band: a stripe written at the fourth band stays at the
/// fourth band when the wall grows.</param>
/// <param name="StyleId">The pattern it is laid in, or <c>0</c> where a block is.</param>
/// <param name="Block">The block it is laid in, or null where a pattern is. Exactly one of the two is stated.</param>
/// <param name="Thickness">How many courses it runs.</param>
public sealed record RoomBandDto(
    [property: WordSet(typeof(RoomParts))] string Part, int Ordinal, long StyleId, SlotBlockDto? Block,
    int Thickness);

/// <summary>One row in the room-style library list (GET /api/room-styles), with the shell it stamps.</summary>
/// <param name="Id">The row number every later route names it by.</param>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Preview">The card picture, drawn through the same code the export runs, so a library is
/// browsed by what its entries look like.</param>
/// <param name="Style">The composed shell as the stamper's own JSON — the same document
/// <c>GET /room-styles/{id}/json</c> answers, and the one a map snapshots when it binds this row. Carried in
/// the list so a caller holding a snapshot can say which row it is by matching the document, which is the
/// only way to say it: a binding records no row id.</param>
public sealed record RoomStyleSummary(long Id, string Name, string Preview, string Style);

/// <summary>The windows a room style cuts through its walls (<see cref="WindowForms"/>). <paramref name="Block"/>
/// is a block id rather than a bound style because the metadata is <b>geometry</b> here — which way a stair
/// climbs, which half a slab fills — and a material resolves its own data from where the cell sits, which would
/// turn every stair in a wall the same way. <paramref name="Data"/> carries only the block's variant (which
/// wood, which dye); the stamper adds the geometry bits.</summary>
/// <param name="HostBlock">The block a window may be cut <em>into</em>, or -1 to cut wherever one fits. On a
/// banded wall a seat chosen by spacing lands half in one band and half in the next; naming the block the wall
/// has to resolve to lets the panel decide instead.</param>
/// <param name="Form">What the opening is filled with, or <c>none</c> for a blank wall.</param>
/// <param name="Block">The block the opening is built from.</param>
/// <param name="Data">That block's variant nibble — which wood, which dye. The geometry bits are the
/// stamper's.</param>
/// <param name="Sill">The course above the storey's own floor the opening starts at.</param>
/// <param name="Width">How wide each opening is cut, in blocks.</param>
/// <param name="Height">How tall each opening is cut.</param>
/// <param name="Spacing">Clear blocks of wall between one opening and the next.</param>
/// <param name="HostData">The variant nibble of that host block.</param>
public sealed record RoomWindowDto(
    [property: WordSet(typeof(WindowForms))] string Form,
    int Block, int Data, int Sill, int Width, int Height, int Spacing,
    int HostBlock = -1, int HostData = 0);

/// <summary>The log ends that run out past the corners where two storeys meet — two per corner, one along each
/// axis. <paramref name="Block"/> -1 is a building whose storeys meet without them.</summary>
/// <param name="Block">The block the log ends are cut from, or -1 for a building whose storeys meet without
/// them.</param>
/// <param name="Data">That block's variant nibble — which wood.</param>
/// <param name="Reach">How far each end runs out past the corner, in blocks.</param>
public sealed record RoomBeamDto(int Block, int Data, int Reach);

/// <summary>The beam over a doorway: stairs in the two corners of its top course, and what spans the middle of
/// a wider one. <paramref name="Form"/> <c>none</c> leaves the opening a plain rectangle.</summary>
/// <param name="Form">The beam's shape, or <c>none</c> to leave the opening a plain rectangle.</param>
/// <param name="Block">The block the two corner stairs are cut from.</param>
/// <param name="Fill">What spans the middle of a wider opening.</param>
/// <param name="FillBlock">The block that middle is built from.</param>
/// <param name="FillData">That block's variant nibble.</param>
public sealed record RoomDoorHeadDto(
    [property: WordSet(typeof(DoorHeadForms))] string Form, int Block,
    [property: WordSet(typeof(DoorHeadFills))] string Fill, int FillBlock, int FillData);

/// <summary>The porch a room style gives a strip of its footprint up for, or absent for a building whose walls
/// stand on the whole of it. <paramref name="RailBlock"/> 0 leaves the deck open to step off anywhere.</summary>
/// <param name="Depth">How deep a strip of footprint the walls give up. The room keeps at least three
/// blocks whatever is asked for.</param>
/// <param name="Inset">How far the deck stops short of each end of the wall it stands on. 0 runs it the
/// full width.</param>
/// <param name="Edge">Which wall it stands on. <c>front</c> follows the building's own front — the wall its
/// doorway is cut through — rather than naming a fixed side.</param>
/// <param name="Roof">The canopy's form.</param>
/// <param name="RailBlock">The block the rail is built from, or 0 for a deck left open to step off
/// anywhere.</param>
public sealed record RoomPorchDto(int Depth, int Inset,
    [property: WordSet(typeof(PorchEdges))] string Edge,
    [property: WordSet(typeof(RoofForms))] string Roof, int RailBlock);

// ── the parts a house is composed from ─────────────────────────────────────────────────────────
// A roof, a storey and a porch are each their own library row for the reason a style is: the level exists so
// a part can be authored once and reused, which a knob living on the house cannot be. Each carries the knobs
// of its part and — where the part has materials of its own — that part's band stacks, in the same
// RoomBandDto shape the house uses, so one editor draws all of them.

/// <summary>One row in the roof library, with the roof it stamps.</summary>
/// <param name="Id">The row number every later route names it by.</param>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Preview">The card picture, drawn through the same code the export runs, so a library is
/// browsed by what its entries look like.</param>
public sealed record RoofStyleSummary(long Id, string Name, string Preview);

/// <summary>A roof style: everything above the eave — the save request plus the row's id, which a room
/// style binds it by. Its bands are the <c>roof</c>, <c>verge</c> and <c>gable</c> parts.</summary>
/// <remarks><c>Seeded</c> says whether the seed folder states this row. A seeded row is rewritten on every start and
/// refuses an edit or a delete (<c>LB6</c>); it is changed by saving a copy.</remarks>
public sealed record RoofStyleDetail(
    long Id, string Name, string Form,
    int Pitch, int Overhang, bool RoofHole, bool RidgeCap,
    IReadOnlyList<RoomBandDto> Bands, int RoofSlab = -1, int RoofSlabData = 0, int RoofStair = -1,
    double RoofWear = 0, bool Seeded = false)
    : RoofStyleSaveRequest(
        Name, Form, Pitch, Overhang, RoofHole, RidgeCap, Bands, RoofSlab, RoofSlabData, RoofStair, RoofWear);

/// <summary>Create or replace a roof style. <paramref name="RoofSlab"/> is the block a half-course rise steps
/// on every odd course, or -1 for a roof laid in whole blocks — the roof's own, since a roof style owns
/// everything above the eave, and the number the slab/pitch pairing is checked against.</summary>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Form">The roof's shape, from <see cref="RoofForms"/>. A <c>shed</c> falls toward the
/// building's front, which is the wall its doorway is cut through.</param>
/// <param name="Pitch">Bands of rise per block travelled inward. 1 is 45°; on a slab roof the same 1 is
/// half as steep, because each course rises half a block.</param>
/// <param name="Overhang">How far the roof reaches past the walls, in blocks. 0 ends it flush and leaves the
/// wall to carry the weather; 1 is an eave.</param>
/// <param name="RoofHole">Whether a flat roof carries a centred hole — the light a windowless room otherwise
/// has none of. A gable has its own volume and never takes one.</param>
/// <param name="RidgeCap">Whether the line the slopes meet on is laid in the <c>verge</c> band rather than
/// the roof's own material. A flat lid has no ridge to cap.</param>
/// <param name="Bands">The material stacks for the parts a roof owns — <c>roof</c>, <c>verge</c> and
/// <c>gable</c>. A part with no bands keeps the built-in finish.</param>
/// <param name="RoofSlab">The block a half-course rise steps on every odd course, or -1 for a roof laid in
/// whole blocks. It is the number the slab/pitch pairing is checked against.</param>
/// <param name="RoofSlabData">That slab's variant nibble — which wood, which stone. Which half of the cube it
/// fills is the stamper's and is not stated here.</param>
/// <param name="RoofStair">The stair a roof laid in whole courses steps in, climbing toward its ridge and hung
/// upside down under its rake, or -1 for a roof laid in cubes. Never with <paramref name="RoofSlab"/>.</param>
/// <param name="RoofWear">0–1; how weathered the roof is: this share of a stair roof's slope laid as whole
/// blocks and of its rim as slabs, and of the courses hung under any roof's edge left out.</param>
public record RoofStyleSaveRequest(
    string Name, [property: WordSet(typeof(RoofForms))] string Form,
    int Pitch, int Overhang, bool RoofHole, bool RidgeCap,
    IReadOnlyList<RoomBandDto> Bands, int RoofSlab = -1, int RoofSlabData = 0, int RoofStair = -1,
    double RoofWear = 0);

/// <summary>One row in the storey library, with the room it stamps. <paramref name="Clear"/> rides along
/// because a house binding a stack of these has to say how tall the stack comes out, and asking the server
/// per keystroke for a number it already sent would be a round trip for an integer.</summary>
/// <param name="Id">The row number every later route names it by.</param>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Clear">The air a player stands in, carried on the row because a house binding a stack of
/// these has to say how tall the stack comes out.</param>
/// <param name="Preview">The card picture of the room it stamps.</param>
public sealed record StoreyStyleSummary(long Id, string Name, int Clear, string Preview);

/// <summary>A storey style: one room, as the save request plus the row's id, which a room style's storey
/// stack names it by. The bands are the <c>wall</c>, <c>post</c> and the three floor zones.</summary>
/// <remarks><c>Seeded</c> says whether the seed folder states this row. A seeded row is rewritten on every start and
/// refuses an edit or a delete (<c>LB6</c>); it is changed by saving a copy.</remarks>
public sealed record StoreyStyleDetail(
    long Id, string Name, int Clear, int BorderWidth, int InlayInset, RoomWindowDto Windows,
    IReadOnlyList<RoomBandDto> Bands, bool Seeded = false)
    : StoreyStyleSaveRequest(Name, Clear, BorderWidth, InlayInset, Windows, Bands);

/// <summary>Create or replace a storey style.</summary>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Clear">The air a player stands in, in blocks. Never under three — a room has to be stood up
/// in.</param>
/// <param name="BorderWidth">How many blocks in from the walls the floor's border ring runs.</param>
/// <param name="InlayInset">How far in from the walls the floor's centred plate starts.</param>
/// <param name="Windows">The openings cut through this storey's wall, or <c>none</c> for a blank one.</param>
/// <param name="Bands">The material stacks for the parts a storey owns — <c>wall</c>, <c>post</c> and the
/// three floor zones. A part with no bands keeps the built-in finish.</param>
public record StoreyStyleSaveRequest(
    string Name, int Clear, int BorderWidth, int InlayInset, RoomWindowDto Windows,
    IReadOnlyList<RoomBandDto> Bands);

/// <summary>One row in the porch library, with the porch it stamps.</summary>
/// <param name="Id">The row number every later route names it by.</param>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Preview">The card picture, drawn through the same code the export runs, so a library is
/// browsed by what its entries look like.</param>
public sealed record PorchStyleSummary(long Id, string Name, string Preview);

/// <summary>A porch style: the strip of footprint the walls give up and what stands on it, as the save
/// request plus the row's id, which a room style binds it by. No bands — a porch's deck is the house's
/// floor and its canopy the roof's material, so what is left to it is its shape.</summary>
/// <remarks><c>Seeded</c> says whether the seed folder states this row. A seeded row is rewritten on every start and
/// refuses an edit or a delete (<c>LB6</c>); it is changed by saving a copy.</remarks>
public sealed record PorchStyleDetail(
    long Id, string Name, int Depth, int Inset, string Edge, string Roof, int RailBlock, bool Seeded = false)
    : PorchStyleSaveRequest(Name, Depth, Inset, Edge, Roof, RailBlock);

/// <summary>Create or replace a porch style.</summary>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Depth">How deep a strip of footprint the walls give up for it. The room keeps at least three
/// blocks whatever is asked for.</param>
/// <param name="Inset">How far the deck stops short of each end of the wall it stands on. 0 runs it the full
/// width.</param>
/// <param name="Edge">Which wall it stands on, from <see cref="PorchEdges"/>. <c>front</c> follows the
/// building's own front — the wall its doorway is cut through — rather than naming a fixed side.</param>
/// <param name="Roof">The canopy's form, from <see cref="RoofForms"/>.</param>
/// <param name="RailBlock">The block the rail is built from, or 0 for a deck left open to step off
/// anywhere.</param>
public record PorchStyleSaveRequest(
    string Name, int Depth, int Inset,
    [property: WordSet(typeof(PorchEdges))] string Edge,
    [property: WordSet(typeof(RoofForms))] string Roof, int RailBlock);

/// <summary>A tree recipe as the library lists it.</summary>
/// <param name="Id">The row a placement names once the recipe is pulled into a map's registry.</param>
/// <param name="Name">What the library lists it under, and the key a pull files it under.</param>
/// <param name="Preview">The card picture, drawn through the grower the export runs, so a tree is picked by
/// what it looks like rather than by its numbers.</param>
/// <param name="Form">Generated from a species, or copied block by block from a world.</param>
/// <param name="Species">The species a generated tree grows as; a copied tree has none.</param>
/// <param name="Height">A generated tree's height in blocks; a copied tree's is its body's.</param>
/// <param name="Builder">Who built a copied tree, credited on the maps that use it.</param>
public sealed record TreeStyleSummary(
    long Id, string Name, string Preview,
    [property: WordSet(typeof(TreeForms))] string Form,
    string? Species, double Height, string? Builder);

/// <summary>A tree recipe (GET /api/tree-styles/{id}): the save request plus the row's id, which a placement
/// names it by once it is pulled into a map's dressing registry.</summary>
/// <remarks><c>Seeded</c> says whether the seed folder states this row. A seeded row is rewritten on every start and
/// refuses an edit or a delete (<c>LB6</c>); it is changed by saving a copy.</remarks>
public sealed record TreeStyleDetail(
    long Id, string Name, string Form, string? Species, double Height, int[][]? Body = null, TreeCut? Cut = null, bool Seeded = false)
    : TreeStyleSaveRequest(Name, Form, Species, Height, Body, Cut);

/// <summary>Where a copied tree was cut: the world it stood in, its foot there, when, and who built it there.
/// Written by the cutter and carried by no other recipe, so a <c>copied</c> row is one somebody took out of a
/// world rather than a block list somebody typed.</summary>
/// <param name="World">The world directory the tree was cut from.</param>
/// <param name="X">The foot's world x — the lowest log, or the lowest block where there is none.</param>
/// <param name="Y">The foot's world y.</param>
/// <param name="Z">The foot's world z.</param>
/// <param name="At">When it was cut, UTC.</param>
/// <param name="Builder">Who built the tree in that world, as a Minecraft name, or null where the cutter was
/// not told. A pull carries it into the map's recipe, and a map the tree stands on credits them as a
/// contributor for its trees.</param>
public sealed record TreeCut(string World, int X, int Y, int Z, DateTime At, string? Builder = null);

/// <summary>Create or replace a tree recipe — one of <b>two</b> trees, which <paramref name="Form"/> picks. A
/// <c>template</c> tree is vanilla and reads its species; a <c>copied</c> tree is cut out of a world and reads
/// only its body. Each form reads only its own fields, so the ones it does not read are inert rather than
/// wrong.</summary>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Form">Which tree this is, from <see cref="TreeForms"/>.</param>
/// <param name="Species">Template only, and required there — the vanilla species, whose row carries the wood, the
/// canopy profile and the proportions. A copied tree states none, since it is made of the blocks it was cut
/// with.</param>
/// <param name="Height">Overall height in blocks, held to 5–40: it scales the species' proportions. Ignored
/// on a copy, whose height is read off its body.</param>
/// <param name="Body">Copied only — the tree's blocks as <c>[x, y, z, id, data]</c> rows, offsets from the
/// foot: the lowest wood block stands at <c>(0, 0, 0)</c> and every block at <c>y 0</c> rests on the ground.
/// A copied recipe's height is read off the body rather than stated.</param>
/// <param name="Cut">Copied only, and required there — where the body was cut (<see cref="TreeCut"/>). A
/// <c>copied</c> save without one is refused <c>DR-COPY</c>.</param>
public record TreeStyleSaveRequest(
    string Name,
    [property: WordSet(typeof(TreeForms))] string Form,
    [property: WordSet(typeof(TreeSpeciesNames))] string? Species,
    double Height,
    int[][]? Body = null,
    TreeCut? Cut = null);

/// <summary>A boulder recipe as the library lists it.</summary>
/// <param name="Id">The row a placement names once the recipe is pulled into a map's registry.</param>
/// <param name="Name">What the library lists it under, and the key a pull files it under.</param>
/// <param name="Preview">The card picture, drawn through the pass that builds it.</param>
public sealed record BoulderStyleSummary(long Id, string Name, string Preview);

/// <summary>A boulder recipe (GET /api/boulder-styles/{id}): the save request plus the row's id.</summary>
/// <remarks><c>Seeded</c> says whether the seed folder states this row. A seeded row is rewritten on every start and
/// refuses an edit or a delete (<c>LB6</c>); it is changed by saving a copy.</remarks>
public sealed record BoulderStyleDetail(
    long Id, string Name, string Form, double Size, bool Mossy, string Rock, double Width, double Height, bool Seeded = false)
    : BoulderStyleSaveRequest(Name, Form, Size, Mossy, Rock, Width, Height);

/// <summary>Create or replace a boulder recipe — a glacial erratic's form, its reach, its width and height against
/// the form's own, what it is cut from and whether moss takes its sky-lit faces.</summary>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Form">The erratic's shape, from <see cref="BoulderForms"/>.</param>
/// <param name="Size">How far the rock reaches from its centre, held to 2–10 blocks — a rock a player takes
/// cover behind rather than one they step over.</param>
/// <param name="Mossy">Whether moss creeps onto the sky-lit faces.</param>
/// <param name="Rock">What the rock is cut from, as a terrain material's own JSON — any of the fourteen kinds
/// a style may be. Resolved in the boulder's own frame, so a mottled rock carries the same mottling to every
/// image of its orbit.</param>
/// <param name="Width">How wide the rock is against the form's own width, held to 0.25–1: 1 the form's own, under
/// it a slab or a blade as long as <c>Size</c> and narrower. Each rock lies on a heading of its own.</param>
/// <param name="Height">How tall the rock is against the form's own height, held to 0.25–3: 1 the form's own,
/// under it a slab, over it a standing stone.</param>
public record BoulderStyleSaveRequest(
    string Name,
    [property: WordSet(typeof(BoulderForms))] string Form,
    double Size, bool Mossy, string Rock, double Width = 1, double Height = 1);

/// <summary>One storey of a house: which storey style fills it, and the clear it takes <em>here</em> —
/// 0 for the storey style's own. The position in the list is the position in the building, ground first, so
/// there is no ordinal on the wire: reordering the list is reordering the house.</summary>
/// <param name="StoreyStyleId">The storey style filling this level.</param>
/// <param name="Clear">The air it takes <em>here</em>, or 0 for the storey style's own.</param>
public sealed record RoomStoreyDto(long StoreyStyleId, int Clear);

/// <summary>A full room style (GET /api/room-styles/{id}): the save request plus the row's id, since an
/// answer that restated the same twenty-five fields would be one shape twice and the two would drift. A part
/// with no bands keeps the built-in finish, the way an unbound theme bucket does. The id is the row
/// number a sketch binds it by.</summary>
/// <remarks><c>Seeded</c> says whether the seed folder states this row. A seeded row is rewritten on every start and
/// refuses an edit or a delete (<c>LB6</c>); it is changed by saving a copy.</remarks>
public sealed record RoomStyleDetail(
    long Id, string Name,
    int FloorDepth, int WallHeight,
    string RoofForm, int Pitch, int Overhang, bool RoofHole, bool RidgeCap,
    int BorderWidth, int InlayInset,
    int StoreyCount, int StoreyClear,
    RoomWindowDto Windows, RoomPorchDto? Porch,
    string Door, int DoorHeight,
    long? RoofStyleId, long? PorchStyleId, IReadOnlyList<RoomStoreyDto> Storeys,
    IReadOnlyList<RoomBandDto> Bands,
    RoomBeamDto? Beams = null, int RoofSlab = -1, int RoofSlabData = 0,
    RoomWindowDto? GableWindows = null, RoomDoorHeadDto? DoorHead = null, int? DoorWidth = null,
    int RoofStair = -1, double RoofWear = 0, string Front = PorchEdges.Front,
    string Footprint = HouseFootprints.Default, bool Seeded = false)
    : RoomStyleSaveRequest(
        Name, FloorDepth, WallHeight, RoofForm, Pitch, Overhang, RoofHole, RidgeCap, BorderWidth, InlayInset,
        StoreyCount, StoreyClear, Windows, Porch, Door, DoorHeight, RoofStyleId, PorchStyleId, Storeys,
        Bands, Beams, RoofSlab, RoofSlabData, GableWindows, DoorHead, DoorWidth, RoofStair, RoofWear, Front,
        Footprint)
{
    /// <summary>The style as the request that would store it unchanged — every field, including the ones an
    /// editor draws no control for. An editor loading a row into a draft takes this rather than restating the
    /// field list, because a restated list is one a later field is added outside of, and what is left out of
    /// the draft is written away on the next save.</summary>
    public RoomStyleSaveRequest AsSaveRequest() => new(
        Name, FloorDepth, WallHeight, RoofForm, Pitch, Overhang, RoofHole, RidgeCap, BorderWidth, InlayInset,
        StoreyCount, StoreyClear, Windows, Porch, Door, DoorHeight, RoofStyleId, PorchStyleId, Storeys,
        Bands, Beams, RoofSlab, RoofSlabData, GableWindows, DoorHead, DoorWidth, RoofStair, RoofWear, Front,
        Footprint);
}

/// <summary>Create or replace a room style (POST /api/room-styles, PUT /api/room-styles/{id}) — a whole
/// building: the parts it is finished in, the numbers that decide its proportions, and the library rows it
/// binds for its roof, its storeys and its porch.</summary>
/// <param name="Name">What the library lists it under.</param>
/// <param name="FloorDepth">How many courses the floor plate runs down.</param>
/// <param name="WallHeight">How many courses of wall stand between the floor and the eave, where the
/// building is one storey. A stack of storeys spends this height instead.</param>
/// <param name="RoofForm">The roof's shape, from <see cref="RoofForms"/>, where no
/// <paramref name="RoofStyleId"/> is bound.</param>
/// <param name="Pitch">Bands of rise per block travelled inward. 1 is 45°.</param>
/// <param name="Overhang">How far the roof reaches past the walls, in blocks. 0 ends it flush.</param>
/// <param name="RoofHole">Whether a flat roof carries a centred hole — the light a windowless room otherwise
/// has none of. A gable never takes one.</param>
/// <param name="RidgeCap">Whether the line the slopes meet on is laid in the <c>verge</c> band rather than
/// the roof's own material.</param>
/// <param name="BorderWidth">How many blocks in from the walls the floor's border ring runs.</param>
/// <param name="InlayInset">How far in from the walls the floor's centred plate starts.</param>
/// <param name="StoreyCount">How many floors are stacked inside. Each but the top carries a slab and a ladder,
/// and 1 is the plain single-storey shell. Where <paramref name="Storeys"/> names rows, this is a count
/// of them rather than a second answer.</param>
/// <param name="StoreyClear">Blocks of air in each storey. 0 spends <paramref name="WallHeight"/> instead,
/// and the stamper never goes below three — a room has to be stood up in.</param>
/// <param name="Windows">The openings cut through the walls, or <c>none</c>.</param>
/// <param name="Porch">The strip of footprint the walls give up, or absent for a building whose walls stand
/// on the whole of it. A bound <paramref name="PorchStyleId"/> supersedes it.</param>
/// <param name="Door">What fills the doorway, by door slug — a closed set, because only these can be broken
/// by an attacker and so only these open a cage. <c>GET /api/room-styles/doors</c> answers it.</param>
/// <param name="DoorHeight">How many courses tall the opening is cut. What it actually clears depends on
/// <paramref name="DoorHead"/>, which takes the top course.</param>
/// <param name="RoofStyleId">A roof library row to wear instead of the flat roof knobs, or absent to use
/// them.</param>
/// <param name="PorchStyleId">A porch library row to wear instead of <paramref name="Porch"/>, or
/// absent.</param>
/// <param name="Storeys">One entry per storey, ground first — which storey style fills it and the clear
/// it takes here. Empty means the building is the single storey the flat knobs describe; the position in the
/// list is the position in the building, so reordering the list is reordering the house.</param>
/// <param name="Bands">The material stacks for the parts the building itself owns. A part with no bands
/// keeps the built-in finish, the way an unbound theme bucket does.</param>
/// <param name="Beams">The log ends that run out past the corners where two storeys meet, or absent for a
/// building whose storeys meet without them.</param>
/// <param name="RoofSlab">The block a half-course rise steps on every odd course, or -1 for a roof laid in
/// whole blocks.</param>
/// <param name="RoofSlabData">That slab's variant nibble — which wood, which stone.</param>
/// <param name="GableWindows">The openings cut through the gable ends, where they differ from the wall's, or
/// absent for a gable left blank.</param>
/// <param name="DoorHead">The beam over the doorway, or absent to leave the opening a plain
/// rectangle.</param>
/// <param name="DoorWidth">How wide the opening is asked for, or absent for the default: a room's door then
/// follows its wall (<c>WX7</c>) and a house's is 2. A stated width on a room is kept a block from each corner and
/// narrowed by one where it cannot centre. An opening one block wide holds a wooden door.</param>
/// <param name="RoofStair">The stair a roof laid in whole courses steps in, or -1 for one laid in cubes.
/// Never with <paramref name="RoofSlab"/>.</param>
/// <param name="RoofWear">0–1; how weathered the roof is.</param>
/// <param name="Front">The wall the doorway is cut through, from <see cref="PorchEdges"/>: <c>front</c> leaves the
/// building's own, read off its footprint.</param>
/// <param name="Footprint">The sample shell the house is drawn on, from <see cref="HouseFootprints"/> — its card
/// and the editor's pictures alike. The library's, and never part of the building a map stamps.</param>
public record RoomStyleSaveRequest(
    string Name,
    int FloorDepth, int WallHeight,
    [property: WordSet(typeof(RoofForms))] string RoofForm, int Pitch, int Overhang, bool RoofHole, bool RidgeCap,
    int BorderWidth, int InlayInset,
    int StoreyCount, int StoreyClear,
    RoomWindowDto Windows, RoomPorchDto? Porch,
    string Door, int DoorHeight,
    long? RoofStyleId, long? PorchStyleId, IReadOnlyList<RoomStoreyDto> Storeys,
    IReadOnlyList<RoomBandDto> Bands,
    // Trailing and defaulted so every existing construction site keeps compiling and keeps meaning "this
    // building has none" — which is what every stored style already was.
    RoomBeamDto? Beams = null, int RoofSlab = -1, int RoofSlabData = 0,
    RoomWindowDto? GableWindows = null, RoomDoorHeadDto? DoorHead = null, int? DoorWidth = null,
    int RoofStair = -1, double RoofWear = 0,
    [property: WordSet(typeof(PorchEdges))] string Front = PorchEdges.Front,
    [property: WordSet(typeof(HouseFootprints))] string Footprint = HouseFootprints.Default);

/// <summary>What an editor draws a room style from: three flat pictures — from above, projected onto its
/// front, and one plane at the scale of the pieces in it — and the building itself, as the columns a 3-D view
/// meshes. A library <em>card</em> carries the section alone, since a grid of them can afford one raster each
/// and not a world each.</summary>
/// <param name="Plan">The style from above.</param>
/// <param name="Section">One plane cut open downward — the view a library card carries, since the isometric
/// is tens of kilobytes.</param>
/// <param name="Columns">The building itself, as the per-column runs a 3-D view meshes — the same shape
/// <c>POST /plan/columns</c> answers for a map. It is the world rather than a picture of it, so the one
/// renderer the studio has draws a house exactly as it draws a board.</param>
/// <param name="Cutaway">One plane drawn at the scale of the pieces in it.</param>
public sealed record RoomStylePreviewDto(
    string Plan, string Section, WorldColumnsDto Columns, string Cutaway);

/// <summary>One field of a material kind (<c>GET /api/terrain/patterns</c>), as the painter's deserializer
/// will accept it. <paramref name="Type"/> is a wire type word — <c>int</c>, <c>bool</c>, <c>material</c>,
/// <c>material[]</c>, <c>band[]</c>, <c>stripe[]</c>, <c>bandStack</c>, or an enum's name, in which case
/// <paramref name="Choices"/> holds its values. A field with no <paramref name="Default"/> is
/// <paramref name="Required"/> and has to be written.</summary>
/// <param name="Name">The key the field is written under.</param>
/// <param name="Type">What kind of value it takes — <c>int</c>, <c>bool</c>, <c>material</c>,
/// <c>material[]</c>, <c>band[]</c>, <c>stripe[]</c>, <c>bandStack</c>, or an enum's name.</param>
/// <param name="Required">Whether it has to be written. A field with no <paramref name="Default"/> is.</param>
/// <param name="Default">What the deserializer uses when it is left out.</param>
/// <param name="Choices">The values an enum-typed field takes, absent for the rest.</param>
public sealed record MaterialFieldDto(
    string Name, string Type, bool Required, object? Default, IReadOnlyList<string>? Choices);

/// <summary>One material kind (<c>GET /api/terrain/patterns</c>): the <c>kind</c> discriminator a theme tags
/// it with, the label a picker offers it under, a sentence on what it draws, and its fields.
/// <para><paramref name="Reads"/> is which facts about a cell it varies with — <c>position</c>, <c>depth</c>,
/// <c>inset</c>, <c>arc</c>, <c>bend</c>, <c>height</c>, <c>team</c> — and therefore where it is legible: a
/// kind reading <c>arc</c> says nothing away from a perimeter, and one reading <c>inset</c> draws rings and
/// falls back off a footprint.</para></summary>
/// <param name="Kind">The discriminator a theme tags it with.</param>
/// <param name="Name">The label a picker offers it under.</param>
/// <param name="Summary">What it draws, in a sentence.</param>
/// <param name="Reads">Which facts about a cell it varies with — <c>position</c>, <c>depth</c>,
/// <c>inset</c>, <c>arc</c>, <c>bend</c>, <c>height</c>, <c>team</c> — and therefore where it is legible: a
/// kind reading <c>arc</c> says nothing away from a perimeter.</param>
/// <param name="Fields">The knobs it takes, as the painter's deserializer will accept them.</param>
public sealed record MaterialKindDto(
    [property: WordSet(typeof(MaterialKind))] string Kind, string Name, string Summary,
    IReadOnlyList<string> Reads, IReadOnlyList<MaterialFieldDto> Fields);

/// <summary>A room style as the stamper's own JSON — the form the export consumes and the form a map
/// snapshots when it binds one.</summary>
/// <param name="StyleJson">The stamper's own JSON for the style, as text.</param>
public sealed record StyleJsonDto(string StyleJson);

/// <summary>One picture of a draft, for a kind whose card is the whole preview — a prop recipe has no building
/// to cut four ways, so what it answers is the section a browse row carries.</summary>
/// <param name="Card">The SVG a browse row and the editor's stage both draw.</param>
public sealed record StyleCardDto(string Card);

/// <summary>One library on its front page (<c>GET /api/library</c>): what it holds and what it looks like, without
/// its rows.</summary>
/// <param name="List">The route its list answers at, <c>roof-styles</c> for <c>GET /api/roof-styles</c>.</param>
/// <param name="Count">How many rows it holds.</param>
/// <param name="Newest">The cards of its newest rows, up to three, as its list carries them.</param>
public sealed record LibraryCount(string List, int Count, IReadOnlyList<string> Newest);

/// <summary>A terrain theme as the painter's own JSON.</summary>
/// <param name="ThemeJson">The painter's own JSON for the theme, as text — the form a sketch snapshots and
/// <c>POST /api/themes/import</c> reads back.</param>
public sealed record ThemeJsonDto(string ThemeJson);

/// <summary>One chest loadout of the library, as a browse row lists it.</summary>
/// <param name="Id">The row.</param>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Stacks">How many stacks it holds.</param>
public sealed record LoadoutSummary(long Id, string Name, int Stacks);

/// <summary>A chest loadout (GET /api/loadouts/{id}): the save request plus the row's id and whether the seed folder states it.</summary>
public sealed record LoadoutDetail(long Id, string Name, string ItemsJson, bool Seeded = false)
    : LoadoutSaveRequest(Name, ItemsJson);

/// <summary>Create or replace a chest loadout: its name and the stacks a chest holds.</summary>
/// <param name="Name">What the library lists it under.</param>
/// <param name="ItemsJson">The stacks as a JSON list, as a dressing chest states them.</param>
public record LoadoutSaveRequest(string Name, string ItemsJson);
