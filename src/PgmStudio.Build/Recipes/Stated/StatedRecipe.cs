using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Trees;
using fNbt;
using PgmStudio.Build.Reading;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Stated;

/// <summary>Builds a recipe the document states.</summary>
public static class StatedRecipe
{
    /// <summary>Every part as it is stated, first to last.</summary>
    public static Stamp Build(BlocksRecipe recipe) => new([.. recipe.Parts.Select(part => Part(part.Name, Laid(part.Cells)))]);

    /// <summary>The part a list of blocks is laid as, with the tile entities among them.</summary>
    public static StampPart Part(string name, IEnumerable<LaidBlock> blocks, IReadOnlyList<NbtCompound>? tiles = null) => new(name, [.. blocks], tiles);

    /// <summary>The blocks a list of rows lays, air left out.</summary>
    internal static IEnumerable<LaidBlock> Laid(IEnumerable<BlockRow> rows) =>
        rows.Where(row => row.Id != Blocks.Air)
            .Select(row => new LaidBlock(row.At.X, row.At.Y, row.At.Z, row.Id, TreeRecipe.IsLeaf(row.Id) ? (row.Data & 3) | PlantPalette.LeafNoDecay : row.Data));
}
