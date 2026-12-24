using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds a body of stated blocks.</summary>
public static class SchematicRecipe
{
    /// <summary>The body round its stated foot, its lowest course a part of its own.</summary>
    public static Stamp Build(SchematicStyle style)
    {
        var blocks = Blocks(style.BodyCells).ToList();
        var lowest = blocks.Select(block => block.Y).DefaultIfEmpty().Min();
        return Stamp.Of(blocks.Select(block => new PartBlock(block.Y == lowest ? StampParts.Foot : StampParts.Body, block)));
    }

    /// <summary>Every stated block but air, the first of a place stated twice, with leaves kept from decaying.</summary>
    public static IEnumerable<LaidBlock> Blocks(IEnumerable<(int X, int Y, int Z, int Id, int Data)> body) =>
        body.Where(at => at.Id != Minecraft.Palette.Blocks.Air).DistinctBy(at => (at.X, at.Y, at.Z))
            .Select(at => new LaidBlock(at.X, at.Y, at.Z, at.Id, TreeRecipe.IsLeaf(at.Id) ? (at.Data & 3) | DressingPalette.LeafNoDecay : at.Data));
}
