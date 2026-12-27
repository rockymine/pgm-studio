using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Cores;

/// <summary>What a core is laid from.</summary>
public static class CoreRecipe
{
    /// <summary>A core: an obsidian casing round lava, open over it where the core states so.</summary>
    public static Stamp Build(CoreSettings core)
    {
        var box = ObjectiveFootprint.Centred(0, 0, core.Size, core.Size).Box(0, core.Height - 1);
        var lava = box.Expand(-core.Shell);
        if (core.OpenTop) lava = lava with { MaxY = box.MaxY };
        var inside = lava.Size.IsSolid;
        return new Stamp([
            StampPart.Of(StampParts.Casing, box.Blocks().Where(at => !inside || !lava.Contains(at.X, at.Y, at.Z)), Blocks.Obsidian),
            StampPart.Of(StampParts.Lava, inside ? lava.Blocks() : [], Blocks.StationaryLava),
        ]);
    }
}
