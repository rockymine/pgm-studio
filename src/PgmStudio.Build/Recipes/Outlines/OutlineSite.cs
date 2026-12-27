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

namespace PgmStudio.Build.Recipes.Outlines;

/// <summary>Where the line round the build areas runs.</summary>
public static class OutlineSite
{
    /// <summary>The line round the build areas, clear of them and of the ground, or nothing where none is left.</summary>
    public static SiteReading? Read(BuildSite site, Piece piece)
    {
        var build = (BuildIntent)piece.Settings!;
        var hollow = Columns.Of(site.Enclosures.SelectMany(enclosure => enclosure.Void));
        var line = OutlineRecipe.Along(build.Areas.Where(area => StampSwitches.On(area.StampsOff, StampSwitches.Outline)).Ground(), build.Holes.Ground(),
            Columns.Of(site.Terrain.Ground.Keys).Except(hollow)).Columns;
        if (line.IsEmpty) return null;
        var middle = (Column)line.Bounds.Centre;
        return new(new OutlineSettings(line.Shifted(-middle.X, -middle.Z)), piece.Placement with { Frame = new Frame(middle) });
    }
}
