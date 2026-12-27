using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Destroyables;

/// <summary>The block a destroyable is laid in, out of the material its intent states.</summary>
public static class DestroyableBlocks
{
    /// <summary>Whether a monument names a style and a size it can be built in.</summary>
    public static bool IsBuildable(DestroyableIntent goal) => DestroyableStyles.TryParse(goal.Style, out var style)
        && goal.Size is not { IsSolid: false } && (style != DestroyableStyle.Block || goal.Size is not null)
        && (goal.BedrockCore is not { } core || core.Within(goal.Extent));

    /// <summary>The material a monument is built in, whatever it asked for, or what it asked for in an unknown style.</summary>
    public static string Resolve(DestroyableIntent goal) =>
        DestroyableStyles.TryParse(goal.Style, out var style) ? Resolve(style, goal.Materials, goal.Size, goal.Core) : goal.Materials;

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

    /// <summary>The material of a goal too big for obsidian.</summary>
    public const string Bulk = "ender stone";

    /// <summary>The material a goal is built in, whatever it asked for.</summary>
    public static string Resolve(DestroyableStyle style, string? materials, BlockSize? size = null, BlockSize? core = null)
    {
        var built = string.IsNullOrWhiteSpace(materials) || !IsBuildable(materials) ? DestroyableMaterials.All[0] : materials;
        return InObsidian(style, built, size, core) > ObsidianLimit ? Bulk : built;
    }

    /// <summary>How many blocks a goal has in the obsidian its material asks for; 0 in another material.</summary>
    public static int InObsidian(DestroyableStyle style, string? materials, BlockSize? size = null, BlockSize? core = null) =>
        BlockId(materials) == Blocks.Obsidian ? ObjectiveFootprint.BlockCount(style, size, core) : 0;

    private static readonly IReadOnlyList<int> Buildable = [.. DestroyableMaterials.All.Select(Blocks.IdOf)];

    private static int? Built(string materials) => Blocks.Matching(materials)
        .Where(block => Buildable.Contains(block.Id) && (block.Data ?? 0) == 0).Select(block => (int?)block.Id).FirstOrDefault();
}
