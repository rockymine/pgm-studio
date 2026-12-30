using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Pads;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Spawners;

/// <summary>What a spawner states.</summary>
/// <param name="Size">The edge of its pad in blocks.</param>
public sealed record SpawnerSettings(int Size);

/// <summary>An item spawner: its pad, where it states a material, and the air the stack lands in.</summary>
public static class SpawnerRecipe
{
    /// <summary>The pad at its frame's y 0 and the drop one over it.</summary>
    public static Stamp Build(SpawnerSettings spawner, BlockState? material) =>
        new([.. material is { } block ? PadRecipe.Build(new PadSettings(spawner.Size), block).Parts : Array.Empty<StampPart>(),
             StampPart.Of(StampParts.Drop, [(0, 1, 0)], Blocks.Air)]);
}
