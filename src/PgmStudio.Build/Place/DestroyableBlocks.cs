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
        if (string.IsNullOrWhiteSpace(materials)) return Obsidian;
        foreach (var id in MaterialIds.Resolve(materials))
            if (Buildable.Contains(id)) return id;
        return Obsidian;
    }

    /// <summary>Whether a match names a material the studio builds; an empty one takes the default.</summary>
    public static bool IsBuildable(string? materials) =>
        string.IsNullOrWhiteSpace(materials) || MaterialIds.Resolve(materials).Any(Buildable.Contains);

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
        var overweight = blocks > ObsidianLimit && BlockId(built) == Obsidian;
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

    private const int Obsidian = 49;
    private static readonly HashSet<int> Buildable = [.. DestroyableMaterials.All.SelectMany(MaterialIds.Resolve)];
}
