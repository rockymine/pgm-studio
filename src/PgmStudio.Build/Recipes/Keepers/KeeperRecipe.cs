using PgmStudio.Build.Place;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Keepers;

/// <summary>What a shop keeper states: nothing, its place says it all.</summary>
public sealed record KeeperSettings;

/// <summary>A shop keeper, which lays no block and holds the two its body fills.</summary>
public static class KeeperRecipe
{
    /// <summary>Two blocks of air at its frame's y 0 and 1.</summary>
    public static Stamp Build(KeeperSettings keeper) =>
        new([StampPart.Of(StampParts.Inside, [(0, 0, 0), (0, 1, 0)], Blocks.Air)]);
}
