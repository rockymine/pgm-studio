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

namespace PgmStudio.Build.Recipes.Stated;

/// <summary>Where a stated recipe stands.</summary>
public static class StatedSite
{
    /// <summary>A stated recipe at its course, or its height over the lowest ground or bed under its foot.</summary>
    public static SiteReading Read(BuildSite site, Piece piece)
    {
        var stated = (RecipeProp)piece.Settings!;
        var built = StatedRecipe.Build(stated.Style);
        return stated.Course is { } course ? At(piece, course, stated.Style) with { Built = built }
            : OnFoot(site, piece, stated.Style, built, (stated.Height as Height.Area)?.Difference ?? 0);
    }
}
