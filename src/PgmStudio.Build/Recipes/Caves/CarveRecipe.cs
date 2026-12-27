using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Paint;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Caves;

/// <summary>What a tunnel, a chamber or a shaft opens in the ground.</summary>
public static class CarveRecipe
{
    private static readonly IReadOnlyList<Mask> Cut =
    [
        new BlockMask([(Blocks.Air, null), (Blocks.Bedrock, null), .. Blocks.Ids(BlockTag.Liquid).Select(id => (id, (int?)null))], Not: true),
        new BesideMask(new BlockStep(0, 1, 0), BlockGroups.Named(BlockGroups.Water)!.Blocks, Not: true),
        new UnheldMask(),
    ];

    /// <summary>The blocks a carve opens, and the ladder up a shaft where the wall behind it stands.</summary>
    public static Stamp Build(CarveSettings carve)
    {
        var opened = Carves.Cut(carve.Carve, carve.Areas, carve.Ground).Where(block => block.Y > 0);
        return new Stamp([
            StampPart.Of(StampParts.Opened, opened, Blocks.Air) with { Masks = Cut },
            StampPart.Of(StampParts.Ladder,
                carve.Areas.SelectMany(area => Carves.Ladder(carve.Carve, area, carve.Ground)).Where(block => block.Y > 0),
                new(Blocks.Ladder, BlockGeometry.Fronting(Side.North))) with
            {
                Masks = [new BlockMask([(Blocks.Air, null)]), new BesideMask(new BlockStep(0, 0, 1), [(Blocks.Air, null)], Not: true), new UnheldMask()],
            },
        ]);
    }
}
