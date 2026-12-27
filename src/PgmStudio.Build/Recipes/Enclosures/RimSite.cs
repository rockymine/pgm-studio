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

namespace PgmStudio.Build.Recipes.Enclosures;

/// <summary>Where the bedrock round an enclosure stands.</summary>
public static class RimSite
{
    /// <summary>The bedrock round every copy of an enclosure, or nothing where none is left.</summary>
    public static SiteReading? Read(BuildSite site, Piece piece)
    {
        var runs = ((EnclosureSettings)piece.Settings!).Copies.SelectMany(copy => copy.BedrockRuns(site.Ground.Columns))
            .Select(run => run with { YFloor = Math.Max(run.YFloor, 0), YTop = Math.Min(run.YTop, VoxelWorld.MaxHeight) }).Where(run => run.YTop > run.YFloor).ToList();
        if (runs.Count == 0) return null;
        var frame = new Frame(ColumnRect.Around(runs.Select(run => run.Cell)).Centre);
        var floor = runs.Min(run => run.YFloor);
        return new(new RimSettings([.. runs.SelectMany(run => Courses(frame.ToLocal(run.Cell), run.YFloor - floor, run.YTop - floor))]),
            new Placement(frame, new Height.Absolute(floor)));
    }
}
