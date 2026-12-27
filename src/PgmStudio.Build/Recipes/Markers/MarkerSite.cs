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

namespace PgmStudio.Build.Recipes.Markers;

/// <summary>Where a marker hangs.</summary>
public static class MarkerSite
{
    /// <summary>A marker over the build height.</summary>
    public static SiteReading Read(BuildSite site, Piece piece) => At(piece, site.MarkerFloor, piece.Settings!);
}
