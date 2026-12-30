using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Recipes.Destroyables;

/// <summary>How much obsidian a destroyable asks a player to break.</summary>
public static class DestroyableBlocks
{
    /// <summary>The most blocks a goal built in obsidian may be.</summary>
    public const int ObsidianLimit = 3;

    /// <summary>How many obsidian blocks a goal's recipe holds where its material asks for obsidian; 0 in another material.</summary>
    public static int InObsidian(DestroyableIntent goal) =>
        Blocks.Matching(goal.Counted).Selects(Blocks.Obsidian, 0) ? goal.Shape?.Count(Blocks.Obsidian) ?? 0 : 0;
}
