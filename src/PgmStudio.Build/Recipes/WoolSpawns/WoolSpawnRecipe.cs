using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Pads;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using fNbt;
using static PgmStudio.Build.Recipes.Chests.ChestRecipe;

namespace PgmStudio.Build.Recipes.WoolSpawns;

/// <summary>What a wool's pad and its chests are laid from.</summary>
public static class WoolSpawnRecipe
{
    /// <summary>A wool's pad, with a stack of two chests set in at each of its places.</summary>
    public static Stamp Build(WoolSpawnSettings wool)
    {
        var stack = new Stamp([new StampInStamp(StampParts.Lower, Chest(wool.Lower), default, 0), new StampInStamp(StampParts.Upper, Chest(wool.Upper), default, 1)]);
        return new Stamp([.. PadRecipe.Build(wool.Pad, null).Parts, .. wool.Chests.Select(at => new StampInStamp(StampParts.Chest, stack, at, 1))]);
    }
}
