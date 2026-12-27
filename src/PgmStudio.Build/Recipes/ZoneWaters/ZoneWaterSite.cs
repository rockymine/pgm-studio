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

namespace PgmStudio.Build.Recipes.ZoneWaters;

/// <summary>Where the water under the build areas lies.</summary>
public static class ZoneWaterSite
{
    /// <summary>The build areas without their holes, where y 0 is still air.</summary>
    public static SiteReading? Read(BuildSite site, Piece piece)
    {
        var build = (BuildIntent)piece.Settings!;
        var zone = build.Areas.Ground().Except(build.Holes.Ground());
        var open = Columns.Where(zone.Bounds, column => zone.Contains(column) && BlockRead.Of(site.World, column.X, ZoneWaterRecipe.Course, column.Z).IsAir);
        if (open.IsEmpty) return null;
        var middle = (Column)open.Bounds.Centre;
        return new(new ZoneWaterSettings(open.Shifted(-middle.X, -middle.Z)), piece.Placement with { Frame = new Frame(middle) });
    }
}
