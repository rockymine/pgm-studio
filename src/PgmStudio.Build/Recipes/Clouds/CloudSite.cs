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

namespace PgmStudio.Build.Recipes.Clouds;

/// <summary>Where a cloud hangs.</summary>
public static class CloudSite
{
    /// <summary>A cloud at the course it states.</summary>
    public static SiteReading Read(BuildSite site, Piece piece)
    {
        var cloud = (CloudProp)piece.Settings!;
        return At(piece, cloud.Course ?? 0, new CloudSettings(cloud.Form, cloud.Reach, cloud.Seed));
    }
}
