using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.World;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Cores;

/// <summary>What a core is laid from.</summary>
public static class CoreRecipe
{
    /// <summary>A core: its recipe's lava as stationary lava in one part, every other block as its casing.</summary>
    public static Stamp Build(CoreSettings core)
    {
        var lava = core.Parts.SelectMany(part => part.Cells).Where(cell => cell.Id != Blocks.Air)
            .ToLookup(cell => HeldLava.IsLava(cell.Id));
        return new Stamp([
            StatedRecipe.Part(StampParts.Casing, StatedRecipe.Laid(lava[false]), core.Parts.SelectMany(stated => stated.Contents ?? []),
                core.Parts.SelectMany(stated => stated.Stands ?? [])),
            StampPart.Of(StampParts.Lava, lava[true].Select(cell => cell.At), Blocks.StationaryLava),
        ]);
    }
}
