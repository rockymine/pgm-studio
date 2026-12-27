using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Signs;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using fNbt;

namespace PgmStudio.Build.Recipes.WoolMonuments;

/// <summary>What a wool is placed on.</summary>
public static class WoolMonumentRecipe
{
    /// <summary>What a wool is placed on, its back to the north: pedestal, open cell, glass cap and sign.</summary>
    public static Stamp Build(WoolMonumentSettings monument)
    {
        var chat = SignRecipe.ChatColor(monument.Color);
        return new Stamp([
            .. SignRecipe.Holder(StampParts.Pedestal, StampParts.Sign,
                [new SignLine("Place the"), new SignLine(WoolColors.Label(monument.Color), chat, Bold: true), new SignLine("Wool", chat), new SignLine("here!")]),
            StampPart.Of(StampParts.Cap, [(0, 2, 0)], TeamColours.Dyed(Blocks.StainedGlass, monument.Color)),
        ]);
    }
}
