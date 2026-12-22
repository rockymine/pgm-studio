using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Render;

/// <summary>The coarse kind a stage image sorts a column's visible block into when the render's job is
/// legibility rather than material identification — not <em>which</em> block, but <em>what kind of thing</em>
/// it is. <see cref="Void"/> is a column with no block recorded at all (unloaded, or a hole nothing covers);
/// every loaded column resolves to exactly one of the other four, via <see cref="BlockRoles"/>, the one
/// classification every render in this suite already shares.</summary>
public enum RenderCategory { Void, Water, Foliage, Structure, Schematic, Ground }

/// <summary>
/// One false-colour palette for <see cref="RenderCategory"/>, shared by every top-down world read-back that
/// draws a legible diagram rather than a photograph (<c>docs/tools/capabilities.md</c>'s renderer section).
///
/// <para><b>Realism is the wrong goal for an image meant to be reasoned from.</b> A world's own materials do
/// not separate at a glance — stone, stone brick, cobblestone, andesite and gravel are all some shade of grey
/// because that is what those blocks look like in the game, so a render that paints them their own colour
/// paints a grey field and calls it done. A stage image exists to answer "where is the foliage, the built
/// structure, the open water, the bare ground" in one look, and the five hues below are chosen for maximum
/// pairwise separation on the colour wheel rather than for any resemblance to the material — verified in
/// <c>RenderCategoriesTests</c> so a future palette edit cannot quietly collapse two categories back into one
/// shade. <see cref="BlockPalette"/> keeps every block's real colour for the renders that are checking a
/// material choice rather than reading the map's shape (the terrain-paint picker, a theme preview, the
/// monument slice dump) — those two jobs want different colours and this table only ever answers the
/// legibility one.</para>
/// </summary>
public static class RenderCategories
{
    /// <summary>No block recorded at all — the same near-black every renderer in this suite already uses for
    /// "no data", so a hole in the world reads the same way in every stage image.</summary>
    public const int VoidRgb = 0x0E0E12;

    /// <summary>Open water — a saturated cyan distinct from every other category here and from the terrain
    /// tones <see cref="Painting.TerrainPalette"/> offers, so a river or a lane reads as water at a glance.</summary>
    public const int WaterRgb = 0x00B4D8;

    /// <summary>A tree or anything grown — a vibrant violet no terrain in the game ever wears, chosen so a
    /// canopy over its own colour of ground still separates from it (the failure a realistic green-on-green
    /// render cannot avoid).</summary>
    public const int FoliageRgb = 0xB026FF;

    /// <summary>A built surface — a strong orange, as far around the wheel from the foliage violet and the
    /// water cyan as the five-colour set allows.</summary>
    public const int StructureRgb = 0xFF7A1F;

    /// <summary>A schematic: a fixed block body, a ship, a balloon, a statue, a hand-built tree, whether drawn out
    /// of layers or placed by the dressing pass. A hot yellow, the last hue in the set with real separation from
    /// the structure orange and the foliage violet, because the question these answer is exactly "is that a
    /// building or a thing standing where a building looks like it is".</summary>
    public const int SchematicRgb = 0xFFD11A;

    /// <summary>Natural ground — deliberately the most desaturated of the five, since it is the backdrop the
    /// other four are meant to stand out against rather than a reading of its own.</summary>
    public const int GroundRgb = 0x8A8578;

    /// <summary>A punchier green used only when a render isolates <see cref="RenderCategory.Ground"/> as the
    /// one category being asked about. <see cref="GroundRgb"/> is deliberately muted for the combined view,
    /// where it is the backdrop the other categories read against — an isolated ground layer has nothing to
    /// sit behind, so it gets a colour worth looking at on its own instead of inheriting the backdrop shade.</summary>
    public const int GroundHighlightRgb = 0x39D353;

    /// <summary>The colour a category reads as when a render isolates it as the one thing being asked about,
    /// rather than one of several categories sharing the frame. Every category but <see cref="RenderCategory.Ground"/>
    /// already reads as a strong accent in the combined view and keeps that same colour; only ground swaps its
    /// backdrop shade for <see cref="GroundHighlightRgb"/>.</summary>
    public static int HighlightOf(RenderCategory category) =>
        category == RenderCategory.Ground ? GroundHighlightRgb : ColourOf(category);

    public static int ColourOf(RenderCategory category) => category switch
    {
        RenderCategory.Void => VoidRgb,
        RenderCategory.Water => WaterRgb,
        RenderCategory.Foliage => FoliageRgb,
        RenderCategory.Structure => StructureRgb,
        RenderCategory.Schematic => SchematicRgb,
        RenderCategory.Ground => GroundRgb,
        _ => VoidRgb,
    };

    public static string NameOf(RenderCategory category) => category switch
    {
        RenderCategory.Void => "void",
        RenderCategory.Water => "water",
        RenderCategory.Foliage => "foliage",
        RenderCategory.Structure => "structure",
        RenderCategory.Schematic => "schematic",
        RenderCategory.Ground => "ground",
        _ => "?",
    };

    /// <summary>Every non-void category, in the order a legend lists them.</summary>
    public static readonly RenderCategory[] Visible =
        [RenderCategory.Ground, RenderCategory.Structure, RenderCategory.Schematic, RenderCategory.Foliage,
         RenderCategory.Water];

    /// <summary>What a column's top block reads as by its material alone: liquid, then foliage, then built, else ground.</summary>
    public static RenderCategory Of(int blockId) =>
        blockId == 0 ? RenderCategory.Void
        : BlockRoles.IsLiquid(blockId) ? RenderCategory.Water
        : BlockRoles.IsTree(blockId) || BlockRoles.IsFlora(blockId) ? RenderCategory.Foliage
        : BlockRoles.IsBuilt(blockId) ? RenderCategory.Structure
        : RenderCategory.Ground;

    /// <summary>What a column reads as by its recorded claim: a schematic, a structure, or ground and foliage by material.</summary>
    public static RenderCategory Of(int blockId, ColumnClaim? claim) =>
        blockId == 0 ? RenderCategory.Void
        : BlockRoles.IsLiquid(blockId) ? RenderCategory.Water
        : claim switch
        {
            null => Of(blockId),
            { Owner.Kind: PieceKinds.Schematic } => RenderCategory.Schematic,
            { Built: true } => RenderCategory.Structure,
            _ => Grown(blockId) ? RenderCategory.Foliage : RenderCategory.Ground,
        };

    private static bool Grown(int blockId) => BlockRoles.IsTree(blockId) || BlockRoles.IsFlora(blockId);
}
