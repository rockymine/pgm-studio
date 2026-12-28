using PgmStudio.Build.Recipes.Trees;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>The blocks the dressing stage places: leaves that never decay, and the flagged upper half of a tall plant.</summary>
public static class PlantPalette
{
    // ── plants ──────────────────────────────────────────────────────────────────
    /// <summary>The dirt variant that is podzol.</summary>
    public const int PodzolData = 2;

    /// <summary>The data of the upper half of a double plant.</summary>
    public const int DoublePlantUpper = 8;

    // ── ground a plant will grow on ─────────────────────────────────────────────
    /// <summary>What a surface block lets grow. A 1.8 grass tuft, fern or flower stays only on grass and dirt
    /// and drops at the first update anywhere else; a dead bush takes sand, hardened and stained clay and dirt;
    /// a cactus takes sand alone; mycelium takes a mushroom and nothing else; farmland takes a crop.</summary>
    public static Soil SoilOf(int blockId) => blockId switch
    {
        Blocks.Grass or Blocks.Dirt => Soil.Fertile,
        Blocks.Mycelium => Soil.Mycelium,
        Blocks.Farmland => Soil.Farmland,
        Blocks.Water or Blocks.StationaryWater => Soil.Water,
        Blocks.Sand => Soil.Sand,
        Blocks.HardenedClay or Blocks.StainedClay => Soil.Clay,
        _ => Soil.None,
    };

    /// <summary>Whether a block on top of a column was <em>stamped</em> there — a room floor, an approach wall,
    /// a monument, an objective — rather than left by the painter. The painter only ever writes terrain
    /// materials, so anything else standing on a surface belongs to something the map is played through, and
    /// neither a path's paving nor a piece's footing may take it.
    ///
    /// <para>Stated once, here, because two passes ask it: the dressing pass, to decide what it may repaint or
    /// stand on, and the scope resolver, to decide which columns are off limits entirely. Two lists would drift
    /// and the drift would show as a road eating a monument.</para></summary>
    public static bool IsStamp(int blockId) => blockId
        is Blocks.Bedrock or Blocks.Obsidian or Blocks.Wool or Blocks.GoldBlock or Blocks.IronBlock
        or Blocks.EmeraldBlock or Blocks.Chest or Blocks.StainedGlass or Blocks.StainedGlassPane or Blocks.Air;

    // ── trees ───────────────────────────────────────────────────────────────────
    /// <summary>The bit that stops the game checking a leaf block for decay. A built map has no growing tree
    /// behind its leaves, so without this the whole crown disappears shortly after the map loads.</summary>
    public const int LeafNoDecay = 4;

    /// <summary>The log-orientation bits that give the <b>all-bark</b> variant: bark on all six faces, no cut-grain
    /// end caps. A built tree's wood is scenery, not a felled trunk, and its limbs run in every direction — so the
    /// wood reads as bark all over rather than showing the pale end grain of an upright log wherever a branch turns.
    /// OR'd onto a wood's two type bits; the colour lookup masks it off (<c>data &amp; 3</c>), so it never disturbs
    /// which wood a log paints as.</summary>
    public const int LogAllBark = 12;

    /// <summary>The woods a tree can be cut from — the block pair each <see cref="Species"/> row names. The six
    /// vanilla pairs, and a willow's dark-oak log under oak leaves, which is how the author's own willows are
    /// built.</summary>
    public static readonly IReadOnlyList<TreeWood> Woods =
    [
        new("oak", Blocks.Log, 0, Blocks.Leaves, 0),
        new("birch", Blocks.Log, 2, Blocks.Leaves, 2),
        new("spruce", Blocks.Log, 1, Blocks.Leaves, 1),
        new("jungle", Blocks.Log, 3, Blocks.Leaves, 3),
        new("acacia", Blocks.Log2, 0, Blocks.Leaves2, 0),
        new("dark oak", Blocks.Log2, 1, Blocks.Leaves2, 1),
        new("willow", Blocks.Log2, 1, Blocks.Leaves, 0),
    ];

    /// <summary>The vanilla species: each its own wood, canopy profile and proportions. The profiles are what
    /// separate them — a notched cone is a spruce and a flat umbrella on a leaning trunk is an acacia, and
    /// neither is a knob setting of the other.</summary>
    public static readonly IReadOnlyList<TreeSpecies> Species =
    [
        // The heights are the vanilla ones, which are shorter than they feel: how much bare trunk a tree shows
        // is its height less its canopy's courses, so a species listed two blocks too tall grows a stalk.
        new("oak", Woods[0], CanopyProfile.Blob, Height: 8, CanopyRadius: 2.6),
        new("birch", Woods[1], CanopyProfile.Blob, Height: 9, CanopyRadius: 2.2),
        new("spruce", Woods[2], CanopyProfile.Cone, Height: 13, CanopyRadius: 3.0),
        new("jungle", Woods[3], CanopyProfile.Blob, Height: 13, CanopyRadius: 3.2),
        new("acacia", Woods[4], CanopyProfile.Umbrella, Height: 8, CanopyRadius: 4.0, Lean: 3),
        new("dark oak", Woods[5], CanopyProfile.Blob, Height: 9, CanopyRadius: 3.4, WideTrunk: true),
        new("willow", Woods[6], CanopyProfile.Weeping, Height: 11, CanopyRadius: 5.0),
    ];

    public static TreeSpecies SpeciesNamed(string? name)
        => Species.FirstOrDefault(species => species.Name == name) ?? Species[0];
}

/// <summary>The kind of ground a plant stands on, as far as what grows on it goes.</summary>
public enum Soil
{
    /// <summary>Nothing grows: paving, stone, gravel, a monument.</summary>
    None,
    /// <summary>Grass and dirt: grass, ferns, flowers and tall grass; a dead bush on dirt; a mushroom on
    /// podzol.</summary>
    Fertile,
    /// <summary>Mycelium: a mushroom, and nothing else.</summary>
    Mycelium,
    /// <summary>Sand: a dead bush or a cactus.</summary>
    Sand,
    /// <summary>Hardened and stained clay: a dead bush.</summary>
    Clay,
    /// <summary>Farmland: a crop, and nothing else.</summary>
    Farmland,
    /// <summary>Water: a lily pad, and nothing else.</summary>
    Water,
}
