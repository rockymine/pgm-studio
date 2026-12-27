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

namespace PgmStudio.Build.Recipes.ControlPoints;

/// <summary>How far the ground falls under a control point.</summary>
public static class ControlPointSite
{
    /// <summary>How far the ground falls away under the pad of a control point.</summary>
    public static SiteReading Read(BuildSite site, Piece piece)
    {
        var point = (ControlPointSettings)piece.Settings!;
        var pad = ControlPointRecipe.Build(point);
        var level = Placer.FloorOf(site.Log, pad, piece.Placement, site.Terrain.Under(point.Layer))(piece.Placement.Frame.Origin);
        var ground = GroundOf(site, pad.Footprint.Select(piece.Placement.Frame.ToMap), point.Layer, StandingOn);
        return new(point with
        {
            Falls = [.. pad.Footprint.Select(cell => new ColumnCourse(cell, level - ground.GetValueOrDefault(piece.Placement.Frame.ToMap(cell), level)))],
        });
    }
}
