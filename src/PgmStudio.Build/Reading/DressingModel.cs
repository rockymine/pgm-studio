using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Clouds;
using PgmStudio.Build.Recipes.Boulders;
using PgmStudio.Build.Recipes.Trees;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Brushes;
using System.Text.Json.Serialization;
using PgmStudio.Fields.Noise;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The ground cover a flora overlay scatters, and how thickly.</summary>
/// <param name="Coverage">0 to 1; the share of eligible ground that carries anything.</param>
/// <param name="Scale">How wide the thick and thin patches are, in blocks.</param>
/// <param name="Octaves">Octaves of the clumping field; more is finer-grained.</param>
/// <param name="FernShare">0 to 1; how much plain cover is fern.</param>
/// <param name="FlowerShare">0 to 1; how much ground the flower fields claim.</param>
/// <param name="FlowerScale">How big a patch of one flower colour gets.</param>
/// <param name="TallShare">0 to 1; how much plain cover is tall grass, kept off goals.</param>
/// <param name="DeadBushShare">0 to 1; dead bush on dry ground: non-cactus sand, clay, dirt.</param>
/// <param name="CactusShare">0 to 1; cactus on sand, up to <see cref="PlantPalette.CactusTallest"/> tall.</param>
/// <param name="LilyShare">0 to 1; lily rafts over open still water; lava floats none.</param>
/// <param name="MushroomShare">0 to 1; mushrooms on podzol and mycelium, two in three brown.</param>
/// <param name="CropShare">0 to 1; share of farmland sown, not thinned by coverage.</param>
/// <param name="Crops">What is sown, one crop per plot; unstated is wheat.</param>
/// <param name="Ripeness">0 to 1; how far crops have grown, varying by plot.</param>
public sealed record FloraSpec(
    double Coverage = 0.45,
    int Scale = 12,
    int Octaves = 3,
    double FernShare = 0.25,
    double FlowerShare = 0.18,
    int FlowerScale = 18,
    double TallShare = 0.0,
    double DeadBushShare = 0.0,
    double CactusShare = 0.0,
    double LilyShare = 0.0,
    double MushroomShare = 0.0,
    double CropShare = 0.0,
    [property: WordSet(typeof(CropKinds))]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? Crops = null,
    double Ripeness = 1.0);

/// <summary>The shape family a boulder takes, each a list of parts of the one boulder brush (see
/// <see cref="BoulderShapes"/>).</summary>
public enum BoulderForm
{
    /// <summary>An erratic: one rounded mass standing on the ground, weathered into broad facets.</summary>
    Round,
    /// <summary>The same mass broken up: angular and heavily weathered.</summary>
    Angular,
    /// <summary>Wide, flat parts with their middle at the surface: a low outcrop.</summary>
    Outcrop,
    /// <summary>Three shrinking stones stacked up: a cairn.</summary>
    Cairn,
}

/// <summary>The four cumulus puffs a <see cref="CloudProp"/> takes. Each is a list of lobes, not a code path —
/// see <see cref="CloudShapes"/>.</summary>
public enum CloudForm
{
    /// <summary>A middling main lobe with five piled round it, one standing tall to the side.</summary>
    Heap,
    /// <summary>The widest, flattest main lobe, long and low, with one tall lobe on its shoulder.</summary>
    Bank,
    /// <summary>A small main lobe crowded by five others, so no one lobe leads.</summary>
    Cluster,
    /// <summary>A long main lobe carrying two tall lobes, one to either side of its middle.</summary>
    Twin,
}

/// <summary>
/// A prop's recipe, named once and referenced by every placement that wears it.
///
/// <para><b>What is placed is a position; what it is made of is a recipe.</b> A board carries 618 trees over
/// 75 distinct recipes and 247 boulders over a handful, so a knob per placement is the same answer written out
/// hundreds of times — and one an author cannot change without editing hundreds of placements. A placement
/// therefore names a key into <see cref="DressingDoc.Styles"/>, the way a shape names a key into the layout's
/// theme registry, and the registry is what a library row is pulled into.</para>
///
/// <para><b>The registry is the document's, not the library's.</b> The world export reads a stored document and
/// has no database to resolve a library row against, and a shipped map must build the same way next year as it
/// did today. So a library row is <em>pulled in</em> — copied into the registry under a key — and the key is
/// what every placement carries. Editing the library row changes the next pull, not a map already written.</para>
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(TreeStyle), "tree")]
[JsonDerivedType(typeof(BoulderStyle), "boulder")]
[JsonDerivedType(typeof(HouseStyleRef), "house")]
[JsonDerivedType(typeof(RecipeStyle), StatedRecipes.Kind)]
public abstract record PropStyle;

/// <summary>One tree, as a recipe: a vanilla species at a height.</summary>
public sealed record TreeStyle : PropStyle
{
    /// <summary>A row in <see cref="PlantPalette.Species"/>, or null for the first of them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Species { get; init; }

    /// <summary>Its height in blocks, which scales the proportions of its species.</summary>
    public double Height { get; init; } = 12;

    /// <summary>The height it is built at.</summary>
    [JsonIgnore] public double Reach => Math.Clamp(Height, 5, 40);

    /// <summary>The wood of its species.</summary>
    [JsonIgnore] public TreeWood Timber => PlantPalette.SpeciesNamed(Species).Wood;
}

/// <summary>One boulder, as a recipe: a glacial erratic's form, its reach, its width and height against the form's
/// own, what it is cut from and whether moss takes its sky-lit faces.</summary>
public sealed record BoulderStyle : PropStyle
{
    public BoulderForm Form { get; init; } = BoulderForm.Round;

    /// <summary>How far the rock reaches from its centre, in blocks. A boulder is an erratic — a mass a glacier
    /// carried and left — so the default is a rock a player takes cover behind rather than one they step
    /// over.</summary>
    public double Size { get; init; } = 4;

    /// <summary>That reach held to the range the editor offers, for the reason <see cref="TreeStyle.Reach"/>
    /// holds a tree's: it sizes both the lobes built and the sample patch a preview cuts.</summary>
    [JsonIgnore] public double Reach => Math.Clamp(Size, 2, 10);

    /// <summary>How wide the rock is against the form's own width, 1 the form's own: under 1 a slab or a blade,
    /// as long as <see cref="Size"/> and narrower. Each rock lies on a heading of its own.</summary>
    public double Width { get; init; } = 1;

    /// <summary>How tall the rock is against the form's own height, 1 the form's own: under 1 a slab, over 1 a
    /// standing stone. It raises every part and where it stands, so a cairn stays stacked and an erratic stays
    /// bedded by the same share.</summary>
    public double Height { get; init; } = 1;

    /// <summary>How rough the rock is, by its <c>share</c> alone; absent, as rough as its form (<see cref="BoulderForms.Share"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StatedRough? Rough { get; init; }

    /// <summary>The share the corners of the rock move by.</summary>
    [JsonIgnore] public double Share => Rough?.Share ?? BoulderForms.Share(Form.ToString().ToLowerInvariant());

    /// <summary>The narrowest and widest <see cref="Width"/> a rock is built at.</summary>
    public const double MinWidth = 0.25, MaxWidth = 1;

    /// <summary>The lowest and tallest <see cref="Height"/> a rock is built at.</summary>
    public const double MinHeight = 0.25, MaxHeight = 3;

    /// <summary><see cref="Width"/> and <see cref="Height"/> held to the range the editor offers.</summary>
    [JsonIgnore] public (double Width, double Height) Proportion =>
        (Math.Clamp(Width, MinWidth, MaxWidth), Math.Clamp(Height, MinHeight, MaxHeight));

    /// <summary>What the rock is cut from — a full terrain material, resolved in the boulder's <em>own</em>
    /// frame rather than the map's, so a mottled rock carries the same mottling to every image of its orbit
    /// instead of sampling whatever the world pattern happens to say where each image landed.</summary>
    public TerrainMaterial Rock { get; init; } = DefaultRock;

    /// <summary>What a boulder without a recipe is cut from.</summary>
    public static readonly TerrainMaterial DefaultRock = new CellPalette(
        Seed: 53, CellSize: 4, Jitter: 2, Warp: 3,
        Palette:
        [
            new SolidMaterial(Minecraft.Palette.Blocks.Stone),
            new SolidMaterial(Minecraft.Palette.Blocks.Cobblestone),
            new SolidMaterial(Minecraft.Palette.Blocks.Stone, 5),
            new SolidMaterial(Minecraft.Palette.Blocks.Stone),
        ]);
}

/// <summary>A building's shell, as a registry entry.</summary>
public sealed record HouseStyleRef : PropStyle
{
    public HouseStyle Shell { get; init; } = new();
}
