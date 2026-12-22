using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Stamping;

/// <summary>The block a destroyable is laid in, out of the material its intent states.</summary>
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

    /// <summary>The material of a goal too big for obsidian.</summary>
    public const string Bulk = "ender stone";

    /// <summary>The material a goal is built in, and the sentence saying what was corrected, or null.</summary>
    public static (string Materials, string? Correction) Resolve(
        DestroyableStyle style, string? materials, BlockSize? size = null, BlockSize? core = null)
    {
        var asked = string.IsNullOrWhiteSpace(materials) ? DestroyableMaterials.All[0] : materials;
        var unknown = !IsBuildable(materials);
        var built = unknown ? DestroyableMaterials.All[0] : asked;

        var blocks = ObjectiveFootprint.BlockCount(style, size, core);
        var overweight = blocks > ObsidianLimit && BlockId(built) == Blocks.Obsidian;
        if (overweight) built = Bulk;

        return (built, (unknown, overweight) switch
        {
            (true, true) =>
                $"states materials '{materials}', which the studio does not build, and as a "
                + $"{DestroyableStyles.Slug(style)} is {blocks} blocks, more than {ObsidianLimit} blocks of obsidian, "
                + $"and is built of {Bulk}",
            (true, false) =>
                $"states materials '{materials}', which the studio does not build, and is built of {built}",
            (false, true) =>
                $"is a {DestroyableStyles.Slug(style)} of {blocks} blocks, more than {ObsidianLimit} blocks of "
                + $"obsidian, and is built of {Bulk}",
            _ => null,
        });
    }

    private static readonly IReadOnlyList<int> Buildable = [.. DestroyableMaterials.All.Select(Blocks.IdOf)];

    private static int? Built(string materials) => Blocks.Matching(materials)
        .Where(block => Buildable.Contains(block.Id) && (block.Data ?? 0) == 0).Select(block => (int?)block.Id).FirstOrDefault();
}
