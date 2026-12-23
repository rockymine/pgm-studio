using fNbt;
using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds a body of stated blocks.</summary>
public static class SchematicRecipe
{
    /// <summary>The body as one part round its stated foot.</summary>
    public static Stamp Build(SchematicStyle style) => new([Body(Blocks(style.BodyCells))]);

    /// <summary>The part a list of blocks is laid as, with the tile entities among them.</summary>
    public static StampPart Body(IEnumerable<LaidBlock> blocks, IReadOnlyList<NbtCompound>? tiles = null) => new(StampParts.Body, [.. blocks], tiles);

    /// <summary>Every stated block but air, the first of a place stated twice, with leaves kept from decaying.</summary>
    public static IEnumerable<LaidBlock> Blocks(IEnumerable<(int X, int Y, int Z, int Id, int Data)> body) =>
        body.Where(at => at.Id != Minecraft.Palette.Blocks.Air).DistinctBy(at => (at.X, at.Y, at.Z))
            .Select(at => new LaidBlock(at.X, at.Y, at.Z, at.Id, TreeRecipe.IsLeaf(at.Id) ? (at.Data & 3) | DressingPalette.LeafNoDecay : at.Data));
}
