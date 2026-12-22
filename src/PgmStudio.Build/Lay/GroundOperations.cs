using PgmStudio.Build.Reading;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>Builds the ground and the bedrock round its enclosures.</summary>
public static class GroundOperations
{
    /// <summary>Lays the whole ground, move by move.</summary>
    public static void Ground(BuildSite site, BuildGround ground) =>
        GroundSteps.Lay(site.Terrain, ground.Columns, ground.Moves, ground.Things);

    /// <summary>Lays the bedrock that closes an enclosure in, one stamp a copy.</summary>
    public static void Rim(BuildSite site, Piece piece, EnclosureSettings enclosure)
    {
        foreach (var copy in enclosure.Copies)
        {
            var runs = copy.BedrockRuns(site.Ground.Columns).ToList();
            if (runs.Count == 0) continue;
            var frame = new Frame(ColumnRect.Around(runs.Select(run => run.Cell)).Centre);
            var floor = Math.Max(runs.Min(run => run.YFloor), 0);
            Placer.Place(site.World, site.Log, StructureStamper.EnclosureRim(runs, frame, floor), new Placement(frame, new Height.Absolute(floor)), piece.Id);
        }
    }
}
