using PgmStudio.Build.Brushes;
using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds clouds of glass.</summary>
public static class CloudRecipe
{
    // Minecraft 1.8: the data of white and of light grey stained glass.
    private const int WhiteGlass = 0, LightGreyGlass = 8;

    /// <summary>The cloud over its flat base, each block under the lobe nearest to it.</summary>
    public static Stamp Build(CloudSettings cloud)
    {
        var blocks = Blob.Blocks(CloudShapes.Of(cloud.Form, cloud.Span, cloud.Seed), cloud.Seed);
        var filled = blocks.Select(block => (block.X, block.Y, block.Z)).ToHashSet();
        return Stamp.Of(blocks.Select(block =>
        {
            var (id, data) = !filled.Contains((block.X, block.Y - 1, block.Z)) ? (Blocks.StainedGlass, LightGreyGlass)
                : block.OnRim ? (Blocks.Glass, 0)
                : (Blocks.StainedGlass, WhiteGlass);
            return new PartBlock($"{StampParts.Lobe}/{block.Lobe + 1}", new LaidBlock(block.X, block.Y, block.Z, id, data));
        }));
    }
}
