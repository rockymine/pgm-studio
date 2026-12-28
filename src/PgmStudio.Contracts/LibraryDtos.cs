
using System.Text.Json;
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
/// <param name="Name">What the library lists it under.</param>
/// <param name="Kind">Its material, whose fields <c>GET /api/terrain/patterns</c> answers.</param>
/// <param name="Params">The serialized <c>TerrainMaterial</c>, as JSON text.</param>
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


/// <summary>One form of a house as the library lists it.</summary>
/// <param name="Id">The row every later route names it by.</param>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Preview">The card picture: the form in oak.</param>
/// <param name="Style">The form as a map states it, as text.</param>
public sealed record HouseStyleSummary(long Id, string Name, string Preview, string Style);

/// <summary>A form of a house (GET /api/house-styles/{id}): the save request, its row and whether the seed folder states it.</summary>
public sealed record HouseStyleDetail(long Id, string Name, JsonElement Style, string Footprint = HouseFootprints.Default, bool Seeded = false)
    : HouseStyleSaveRequest(Name, Style, Footprint);

/// <summary>Create or replace a form of a house.</summary>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Style">The form, as a map states it.</param>
/// <param name="Footprint">The sample shell the library draws it on.</param>
public record HouseStyleSaveRequest(string Name, JsonElement Style,
    [property: WordSet(typeof(HouseFootprints))] string Footprint = HouseFootprints.Default);

/// <summary>One paint of a house as the library lists it.</summary>
/// <param name="Id">The row every later route names it by.</param>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Preview">Its card, on the form of its name or a sample.</param>
/// <param name="Paint">The rules as a map states them, as text.</param>
public sealed record HousePaintSummary(long Id, string Name, string Preview, string Paint);

/// <summary>A paint of a house (GET /api/house-paints/{id}): the save request, its row, what each rule paints in words, and whether the seed folder states it.</summary>
public sealed record HousePaintDetail(long Id, string Name, JsonElement Paint, IReadOnlyList<string> Paints, bool Seeded = false)
    : HousePaintSaveRequest(Name, Paint);

/// <summary>Create or replace a paint of a house.</summary>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Paint">Paint rules on its parts; <c>height</c> counts from its floor.</param>
public record HousePaintSaveRequest(string Name, JsonElement Paint);

/// <summary>A house to draw without saving it (POST /api/house-styles/preview).</summary>
/// <param name="Style">Its form, or null for a sample house.</param>
/// <param name="Paint">Its paint, or null for oak.</param>
public sealed record HousePreviewRequest(JsonElement? Style = null, JsonElement? Paint = null);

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

/// <summary>A tree recipe (GET /api/tree-styles/{id}); a seeded row refuses edit and delete (<c>LB6</c>).</summary>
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
    long Id, string Name, string Form, double Size, string Rock, double Width, double Height, StatedRough? Rough = null, bool Seeded = false)
    : BoulderStyleSaveRequest(Name, Form, Size, Rock, Width, Height, Rough);

/// <summary>Create or replace a boulder recipe.</summary>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Form">Its shape, from <see cref="BoulderForms"/>.</param>
/// <param name="Size">Blocks from its centre to its edge, 2 to 10.</param>
/// <param name="Rock">Its material as JSON, any kind a terrain style may be.</param>
/// <param name="Width">Its width as a share of the form's own, 0.25 to 1.</param>
/// <param name="Height">Its height as a share of the form's own, 0.25 to 3.</param>
/// <param name="Rough">A <c>share</c> alone, 0 to 0.5; absent, as rough as its form.</param>
public record BoulderStyleSaveRequest(
    string Name,
    [property: WordSet(typeof(BoulderForms))] string Form,
    double Size, string Rock, double Width = 1, double Height = 1, StatedRough? Rough = null);

/// <summary>A draft building, tree or boulder as an editor turns it in 3-D.</summary>
/// <param name="Columns">The stamped blocks, column by column.</param>
public sealed record TurnablePreviewDto(WorldColumnsDto Columns);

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

/// <summary>A tree or boulder style as the JSON a map states it in.</summary>
/// <param name="StyleJson">The stamper's own JSON for the style, as text.</param>
public sealed record StyleJsonDto(string StyleJson);

/// <summary>One picture of a draft, for a kind whose card is the whole preview — a prop recipe has no building
/// to cut four ways, so what it answers is the section a browse row carries.</summary>
/// <param name="Card">The SVG a browse row and the editor's stage both draw.</param>
public sealed record StyleCardDto(string Card);

/// <summary>One library on its front page (<c>GET /api/library</c>), without its rows.</summary>
/// <param name="List">The route its list answers at, as <c>tree-styles</c>.</param>
/// <param name="Count">How many rows it holds.</param>
/// <param name="Newest">The cards of its newest rows, up to three.</param>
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
/// <param name="ItemsJson">The stacks as a JSON list, as a decoration chest states them.</param>
public record LoadoutSaveRequest(string Name, string ItemsJson);
