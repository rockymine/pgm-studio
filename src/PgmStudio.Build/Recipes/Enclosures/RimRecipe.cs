using PgmStudio.Build.Place;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Enclosures;

/// <summary>Builds the bedrock ring round an enclosure and the slab over it.</summary>
public static class RimRecipe
{
    /// <summary>The bedrock of the ring and the slab, as one part.</summary>
    public static Stamp Build(RimSettings rim) => new([StampPart.Of(StampParts.Rim, rim.Blocks, Blocks.Bedrock)]);
}
