using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Destroyables;

/// <summary>The block a destroyable counts, out of the material its intent states.</summary>
public static class DestroyableBlocks
{
    /// <summary>The block a material match names, or obsidian where it names none the studio builds.</summary>
    public static int BlockId(string? materials)
    {
        if (string.IsNullOrWhiteSpace(materials)) return Blocks.Obsidian;
        return Built(materials) ?? Blocks.Obsidian;
    }

    /// <summary>Whether a match names a material the studio builds; an empty one takes the default.</summary>
    public static bool IsBuildable(string? materials) =>
        string.IsNullOrWhiteSpace(materials) || Built(materials) is not null;

    /// <summary>The most blocks a goal built in obsidian may be.</summary>
    public const int ObsidianLimit = 3;

    /// <summary>How many obsidian blocks a goal's recipe holds where its material asks for obsidian; 0 in another material.</summary>
    public static int InObsidian(DestroyableIntent goal) =>
        BlockId(goal.Materials) == Blocks.Obsidian ? goal.Shape?.Count(Blocks.Obsidian) ?? 0 : 0;

    private static readonly IReadOnlyList<int> Buildable = [.. DestroyableMaterials.All.Select(Blocks.IdOf)];

    private static int? Built(string materials) => Blocks.Matching(materials)
        .Where(block => Buildable.Contains(block.Id) && (block.Data ?? 0) == 0).Select(block => (int?)block.Id).FirstOrDefault();
}
