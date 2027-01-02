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
    public static Stamp Build(BlocksRecipe recipe) => new([.. recipe.Parts.Select(part => Part(part.Name, Laid(part.Cells), part.Contents, part.Stands))]);

    /// <summary>The part a list of blocks is laid as, with what <paramref name="contents"/> say of those among them.</summary>
    public static StampPart Part(string name, IEnumerable<LaidBlock> blocks, IEnumerable<BlockContents>? contents = null,
        IEnumerable<ArmourStand>? stands = null)
    {
        List<LaidBlock> laid = [.. blocks];
        var figures = stands?.Select(StandEntities.Of).ToList();
        if (contents is null) return new(name, laid) { Figures = figures };
        var byPlace = laid.ToDictionary(block => (block.X, block.Y, block.Z), block => block.Id);
        List<NbtCompound> tiles =
        [
            .. from held in contents
               where held.Place is { } at && byPlace.TryGetValue(at, out var id) && BlockTiles.Holds(id)
               select BlockTiles.Of(held, held.At[0], held.At[1], held.At[2], byPlace[held.Place!.Value]),
        ];
        return new(name, laid, tiles.Count > 0 ? tiles : null) { Figures = figures };
    }

    /// <summary>The blocks a list of rows lays, air left out.</summary>
    internal static IEnumerable<LaidBlock> Laid(IEnumerable<BlockRow> rows) =>
        rows.Where(row => row.Id != Blocks.Air)
            .Select(row => new LaidBlock(row.At.X, row.At.Y, row.At.Z, row.Id, TreeRecipe.IsLeaf(row.Id) ? (row.Data & 3) | PlantPalette.LeafNoDecay : row.Data));
}
