using PgmStudio.Build.Place;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.Place.SiteReadings;

namespace PgmStudio.Build.Recipes.Trees;

/// <summary>Where a tree stands.</summary>
public static class TreeSite
{
    /// <summary>A tree on the lowest ground under its foot.</summary>
    public static SiteReading Read(BuildSite site, Piece piece)
    {
        var tree = new TreeSettings(((TreeProp)piece.Settings!).Style, ((TreeProp)piece.Settings!).Seed);
        return OnFoot(site, piece, tree, TreeRecipe.Build(tree));
    }
}
