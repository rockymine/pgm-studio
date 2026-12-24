using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds a recipe the document states.</summary>
public static class StatedRecipe
{
    /// <summary>Every part as it is stated, first to last.</summary>
    public static Stamp Build(RecipeStyle recipe) => new([.. recipe.Parts.Select(part => new StampPart(part.Name, [.. Laid(part.Cells)]))]);

    private static IEnumerable<LaidBlock> Laid(IEnumerable<BlockRow> rows) =>
        rows.Where(row => row.Id != Blocks.Air)
            .Select(row => new LaidBlock(row.At.X, row.At.Y, row.At.Z, row.Id, TreeRecipe.IsLeaf(row.Id) ? (row.Data & 3) | DressingPalette.LeafNoDecay : row.Data));
}
