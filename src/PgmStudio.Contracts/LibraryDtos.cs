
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

/// <summary>Both views of one material (POST /api/terrain/material-preview): <paramref name="Plan"/> is one
/// course seen from above — where a voronoi, a noise field and a wall run vary — and <paramref name="Section"/>
/// is one row of columns cut open downward, the axis a layer stack varies along.</summary>
/// <param name="Plan">One course seen from above — where a voronoi, a noise field and a wall run vary.</param>
/// <param name="Section">One row of columns cut open downward — the axis a layer stack varies along.</param>
public sealed record MaterialPreviewDto(string Plan, string Section);

/// <summary>A theme previewed (POST /api/terrain/theme-preview).</summary>
/// <param name="Section">A sample plateau the theme paints, cut open downward.</param>
public sealed record ThemePreviewDto(string Section);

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

/// <summary>One list of paint rules as the library lists it: a theme, or the paint of a house.</summary>
/// <param name="Id">The row every later route names it by.</param>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Preview">Its card, on a sample plateau or a house.</param>
/// <param name="Paint">The rules as a map states them, as text.</param>
public sealed record PaintSummary(long Id, string Name, string Preview, string Paint);

/// <summary>One list of paint rules (GET /api/themes/{id}, GET /api/house-paints/{id}): the save request and its row.</summary>
/// <param name="Id">The row every later route names it by.</param>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Paint">The rules, a later one over an earlier one.</param>
/// <param name="Paints">What each rule paints in words, on a house.</param>
/// <param name="Seeded">Whether the studio ships it and only a copy can change.</param>
public sealed record PaintDetail(long Id, string Name, JsonElement Paint, IReadOnlyList<string>? Paints = null, bool Seeded = false)
    : PaintSaveRequest(Name, Paint);

/// <summary>Create or replace a theme or the paint of a house.</summary>
/// <param name="Name">What the library lists it under.</param>
/// <param name="Paint">Its rules, whose <c>height</c> counts from the floor of a house.</param>
public record PaintSaveRequest(string Name, JsonElement Paint);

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

/// <summary>One picture of a draft whose card is the whole preview.</summary>
/// <param name="Card">The SVG a browse row and the editor draw.</param>
public sealed record StyleCardDto(string Card);

/// <summary>One library on its front page (<c>GET /api/library</c>), without its rows.</summary>
/// <param name="List">The route its list answers at, as <c>tree-styles</c>.</param>
/// <param name="Count">How many rows it holds.</param>
/// <param name="Newest">The cards of its newest rows, up to three.</param>
public sealed record LibraryCount(string List, int Count, IReadOnlyList<string> Newest);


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

/// <summary>A kit of the library as a list shows it.</summary>
/// <param name="Id">The row.</param>
/// <param name="Name">The library name.</param>
/// <param name="Stacks">How many stacks it carries, armour aside.</param>
public sealed record SavedKitSummary(long Id, string Name, int Stacks);

/// <summary>One kit of the library.</summary>
/// <param name="Id">The row.</param>
/// <param name="Name">The library name.</param>
/// <param name="KitJson">The kit, as <c>intent.kits</c> states one.</param>
/// <param name="Seeded">Whether it is a built-in entry.</param>
public sealed record SavedKitDetail(long Id, string Name, string KitJson, bool Seeded = false)
    : SavedKitSaveRequest(Name, KitJson);

/// <summary>A kit to save in the library.</summary>
/// <param name="Name">The library name.</param>
/// <param name="KitJson">The kit, as <c>intent.kits</c> states one.</param>
public record SavedKitSaveRequest(string Name, string KitJson);
