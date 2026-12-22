using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>One door a room may be stamped with, a row of <see cref="DoorMaterials"/>.</summary>
/// <param name="Slug">What a room style names the door by.</param>
/// <param name="Label">The door as an author reads it in the picker.</param>
public sealed record DoorOptionDto(string Slug, string Label);

/// <summary>One biome a field may name (<c>GET /api/terrain/biomes</c>). Served rather than restated in the
/// client, because the ids and their names live in <c>Minecraft.Palette.Biome</c> and a second copy is how a
/// picker comes to offer a biome the export writes as something else.</summary>
/// <param name="Id">The byte a chunk's <c>Biomes</c> array carries.</param>
/// <param name="Name">The biome as an author reads it.</param>
/// <param name="Hex">The grass colour it tints ground with, so a picker shows what choosing it does. Swampland
/// is two-tone and answers the one its field shows at the origin.</param>
/// <param name="Foliage">The colour it tints leaves and vines with.</param>
/// <param name="Water">The colour it tints water with — white everywhere but swampland.</param>
/// <param name="SharesTintWith">The other biomes whose grass, foliage and water are all this one's: the same
/// ground in any picture, so choosing between them changes nothing a player sees.</param>
public sealed record BiomeOptionDto(int Id, string Name, string Hex, string Foliage, string Water,
                                    IReadOnlyList<string> SharesTintWith);

/// <summary>One house-style field that names a block for its <b>geometry</b>
/// (<c>GET /api/room-styles/block-kinds</c>). A stair turns a corner by its own facing and a slab fills half
/// its cube, so a field asking for one gets nothing it can use from the other — which is what <c>HS1</c>
/// refuses, in these very words.</summary>
/// <param name="Field">The field's name in the document a style is saved as.</param>
/// <param name="Kind">The kind of block it takes.</param>
/// <param name="When">The other statement that puts the field in play — a door head's fill, a window's
/// form — or null for a field that takes its kind whenever it names a block at all.</param>
/// <param name="Means">What the geometry does with the block, and what a block of another kind builds
/// instead.</param>
/// <param name="AlsoAt">The other paths the same field is stated at.</param>
public sealed record HouseBlockFieldDto(
    string Field, [property: WordSet(typeof(BlockKinds))] string Kind, string? When, string Means,
    IReadOnlyList<string> AlsoAt);

/// <summary>One kind of block a house-style field may ask for, with every id of it
/// (<c>GET /api/room-styles/block-kinds</c>).</summary>
/// <param name="Kind">The word a field names the kind by.</param>
/// <param name="Blocks">Every block that carries the geometry, with the material it is cut from — which is
/// what <c>HS4</c> pairs a door head's stair and its slab fill by.</param>
public sealed record HouseBlockKindDto(
    [property: WordSet(typeof(BlockKinds))] string Kind, IReadOnlyList<HouseBlockOptionDto> Blocks);

/// <summary>One block of a kind, as a picker receives it.</summary>
/// <param name="Id">The block id the export places.</param>
/// <param name="Data">Its variant nibble — which wood, which stone.</param>
/// <param name="Name">The block as an author reads it.</param>
/// <param name="Material">What it is cut from — <c>sandstone</c>, <c>dark oak</c>.</param>
/// <param name="Hex">The colour the export places, so a swatch cannot promise another.</param>
public sealed record HouseBlockOptionDto(int Id, int Data, string Name, string Material, string Hex);

/// <summary>What kind of block each house-style field takes, and the blocks of each kind
/// (<c>GET /api/room-styles/block-kinds</c>).</summary>
/// <param name="Fields">Every field that names a block for its geometry.</param>
/// <param name="Kinds">The kinds those fields name, each with its ids.</param>
public sealed record HouseBlockKindsDto(
    IReadOnlyList<HouseBlockFieldDto> Fields, IReadOnlyList<HouseBlockKindDto> Kinds);

/// <summary>The words a library house style's name is made of (<c>GET /api/room-styles/name-words</c>) — the
/// two lists <c>HS19</c> reads a name against.</summary>
/// <param name="Describing">What may come before the last word: materials, colours, roof forms and how the
/// building is put together.</param>
/// <param name="Buildings">What the last word may be: the kind of building it is.</param>
public sealed record HouseNameWordsDto(IReadOnlyList<string> Describing, IReadOnlyList<string> Buildings);

/// <summary>One block of the game's version (<c>GET /api/blocks</c>).</summary>
/// <param name="Id">The block id.</param>
/// <param name="Data">The data value that picks this kind of it.</param>
/// <param name="Name">The game's name, which a document may state.</param>
/// <param name="Material">The Bukkit name <c>map.xml</c> uses.</param>
/// <param name="Hex">Its colour from above.</param>
/// <param name="Tags">The groupings it belongs to, such as <c>stair</c>.</param>
/// <param name="Meaning">What the rest of its data states, such as <c>axis</c>.</param>
public sealed record BlockDto(int Id, int Data, string Name, string Material, string Hex, IReadOnlyList<string> Tags,
    string Meaning);

/// <summary>One block a terrain-paint material may resolve to, as the block picker receives it
/// (<c>GET /api/terrain/blocks</c>). <see cref="Hex"/> is the colour the export actually places, so a swatch
/// cannot promise a block a different colour.
/// <para><see cref="InFamily"/> says which kind of group <see cref="Group"/> names: a <b>tone family</b>, the
/// set of blocks that read as one ground and the unit a pattern is filled from, or one of the three
/// sixteen-shade colour families, whose members are shades of one block and are chosen from a swatch row
/// instead. The list arrives in group order, so grouping the flagged blocks by <see cref="Group"/> recovers
/// the families whole, in the order they are offered.</para></summary>
/// <param name="Id">The block id the export places.</param>
/// <param name="Data">Its variant nibble — which wood, which dye, which stone.</param>
/// <param name="Name">The block as an author reads it.</param>
/// <param name="Group">The family it is offered under, which <paramref name="InFamily"/> says the kind
/// of.</param>
/// <param name="Hex">The colour the export actually places, so a swatch cannot promise a different
/// one.</param>
/// <param name="InFamily">Whether <paramref name="Group"/> names a <b>tone family</b> — the set of blocks
/// that read as one ground, and the unit a pattern is filled from — or one of the sixteen-shade colour
/// families, whose members are shades of one block chosen from a swatch row.</param>
/// <param name="Top">How the block reads on the face the <b>surface</b> and <b>rim</b> buckets paint.</param>
/// <param name="Side">How it reads on the face the <b>wall</b> and <b>fill</b> buckets paint. Equal to
/// <paramref name="Top"/> for a block wearing one sprite on every face, which is most of them.</param>
public sealed record PaintBlockDto(int Id, int Data, string Name, string Group, string Hex, bool InFamily,
                                   FaceLookDto? Top = null, FaceLookDto? Side = null);

/// <summary>
/// What a block looks like on one face, beyond the one colour it averages to.
///
/// <para>A mean says what a pixel of it is worth and little about what it reads as. Stone and cobblestone
/// are four counts apart per channel and differ by a factor of 2.5 in <paramref name="Contrast"/>; andesite
/// and its polished variant are four apart and close in contrast, and what separates them is the bevel in
/// <paramref name="Construction"/>. Two blocks of one tone family whose contrast matches have nothing to
/// tell them apart at distance; two of near-identical colour whose contrast differs sharply read as a seam
/// rather than as one ground.</para>
///
/// <para><paramref name="Texture"/> answers what no number can: two blocks naming the same sprite are the
/// same block on that face. Sandstone, smooth sandstone and the double sandstone slab all wear
/// <c>sandstone_top</c>, so a <em>surface</em> pattern built from two of them has one block in it whatever
/// the document says — while a <em>wall</em> pattern from the same two has two.</para>
///
/// <para>Measured off the 1.8 textures: <paramref name="Contrast"/> is the standard deviation of luma over
/// the sprite's opaque pixels and <paramref name="Colours"/> the count of distinct RGB values in its 256 —
/// five means a hand-picked ramp, two hundred a generated field.</para>
/// </summary>
/// <param name="Texture">The 1.8 sprite this face wears.</param>
/// <param name="Contrast">Spread of luma over the sprite's opaque pixels.</param>
/// <param name="Colours">Distinct RGB values in the sprite.</param>
/// <param name="Construction">How the sprite is drawn, from a closed set of words
/// (<c>GET /terrain/looks</c> names them all): <c>inlaid</c>, <c>masonry</c>, <c>tiled</c>,
/// <c>panelled</c>, <c>bevelled</c>, <c>dithered</c>, <c>ramped</c>, <c>grained-x</c>, <c>grained-y</c>,
/// <c>flat</c>. Not exclusive — stone brick is masonry and bevelled.</param>
public sealed record FaceLookDto(string Texture, double Contrast, int Colours,
                                 IReadOnlyList<string> Construction);

/// <summary>One construction word and what it means, for a caller that would rather read the set than a
/// list of blocks (<c>GET /terrain/looks</c>).</summary>
/// <param name="Flag">The word, as it appears in a face's <c>construction</c>.</param>
/// <param name="Means">What the word says about how the sprite is drawn.</param>
public sealed record LookFlagDto(string Flag, string Means);
