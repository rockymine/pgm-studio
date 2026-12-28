using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.Place.SiteReadings;

namespace PgmStudio.Build.Recipes.Markers;

/// <summary>Where a marker hangs.</summary>
public static class MarkerSite
{
    /// <summary>A marker at the height its goal states, else over the build height.</summary>
    public static SiteReading Read(BuildSite site, Piece piece) => ((MarkerSettings)piece.Settings!).Stated
        ? new(piece.Settings!) : At(piece, site.MarkerFloor, piece.Settings!);
}
