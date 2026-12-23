using System.Text.Json;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Api.Services;

/// <summary>Each island's team, filled in on the footprint a layout rasterizes to — a spawn's team owns its island,
/// else a wool's owner, else it stays neutral — so the intent carries it downstream and Configure opens with it
/// assigned. What the generator does to the board it hands over.</summary>
public static class IslandAssignment
{
    public static void Assign(SketchLayout layout, MapIntent intent)
    {
        var footprint = SketchRasterizer.RasterizeColumns(JsonSerializer.Serialize(layout, SketchLayout.Json))
            .Select(column => new Column(column.X, column.Z));
        foreach (var (islandId, team) in TeamTerritory.Assign(footprint, intent)) intent.IslandTeams[islandId] = team;
    }
}
