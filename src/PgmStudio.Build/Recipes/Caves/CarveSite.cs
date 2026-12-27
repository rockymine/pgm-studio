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

namespace PgmStudio.Build.Recipes.Caves;

/// <summary>The ground over a carve.</summary>
public static class CarveSite
{
    /// <summary>The ground over a carve.</summary>
    public static SiteReading Read(BuildSite site, Piece piece)
    {
        var (carve, frame) = ((CarveSpec)piece.Settings!, piece.Placement.Frame);
        var ground = new CarveGround((x, z) => site.Terrain.Ground.TryGetValue(frame.ToMap((x, z)), out var top) ? top : null);
        return new(new CarveSettings(carve, [.. carve.Areas.Where(area => area.Images.Contains(piece.Id.Image)).Select(area => area.Drawn)], ground));
    }
}
