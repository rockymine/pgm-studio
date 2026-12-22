using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Render;

/// <summary>The coarse kind of a column's visible block; <see cref="Void"/> is a column with no block at all.</summary>
public enum RenderCategory { Void, Water, Foliage, Structure, Schematic, Ground }

/// <summary>The five colours a top-down paints <see cref="RenderCategory"/> in, and the category of each block.</summary>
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
        blockId == Blocks.Air ? RenderCategory.Void
        : Blocks.Is(blockId, BlockTag.Liquid) ? RenderCategory.Water
        : Blocks.Is(blockId, BlockTag.Tree | BlockTag.Growing) ? RenderCategory.Foliage
        : Blocks.Is(blockId, BlockTag.Built) ? RenderCategory.Structure
        : RenderCategory.Ground;

    /// <summary>What a column reads as by the piece owning its top, or by its material on ground and plants.</summary>
    public static RenderCategory Of(int blockId, PieceId? owner) =>
        blockId == Blocks.Air ? RenderCategory.Void
        : Blocks.Is(blockId, BlockTag.Liquid) ? RenderCategory.Water
        : owner switch
        {
            null => Of(blockId),
            { Kind: PieceKinds.Schematic } => RenderCategory.Schematic,
            { Built: true } => RenderCategory.Structure,
            _ => Grown(blockId) ? RenderCategory.Foliage : RenderCategory.Ground,
        };

    private static bool Grown(int blockId) => Blocks.Is(blockId, BlockTag.Tree | BlockTag.Growing);
}
