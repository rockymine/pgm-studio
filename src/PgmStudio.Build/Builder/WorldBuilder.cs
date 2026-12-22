using PgmStudio.World;
using PgmStudio.Intent;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Stamping;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Build.Builder;

/// <summary>Builds a map's world from its documents, stage by stage.</summary>
public static class WorldBuilder
{
    /// <summary>The world of a layout and an intent, whole or up to one stage.</summary>
    /// <param name="layoutJson">The sketch layout.</param>
    /// <param name="intent">The game settings.</param>
    /// <param name="stopAfter">The stage or carve to end with, or null.</param>
    /// <param name="placesJson">The places its paint rules name, or null.</param>
    public static BuiltWorld Build(string layoutJson, MapIntent intent, string? stopAfter = null, string? placesJson = null)
    {
        var map = PieceReader.Read(layoutJson, intent, placesJson);
        return BuildOn(map with { Options = map.Options with { StopAfter = stopAfter } });
    }

    /// <summary>The world of a read map, up to its last stage or the first one refused.</summary>
    public static BuiltWorld BuildOn(ReadMap map)
    {
        var (intent, options, ground) = (map.Intent, map.Options, map.Ground);
        var terrain = TerrainBuilder.Read(ground.Columns, ground.ThingLayers);
        var (world, provenance) = (terrain.World, terrain.Record);

        var maxBuildHeight = Math.Min(BuildCeiling.Of(BuildCeiling.Surface(terrain.Ground.Values)),
                                      VoxelWorld.MaxHeight - 1);
        var standing = new Standing(intent, provenance)
        {
            Fold = map.Fold, BuiltHeight = maxBuildHeight, DoorsOf = options.DoorsOf ?? (wool => wool.Doors), MaterialOf = MaterialOf,
        };
        var site = new BuildSite(map, terrain, standing)
        {
            MarkerFloor = Math.Clamp(maxBuildHeight + BuildCeiling.MarkerOver, 0, VoxelWorld.MaxHeight - GoalMarkerStamper.Size),
        };
        var built = site.Answers;
        built.AddRange(ground.Raised);

        BuiltWorld Stopped(StageEnd? ended)
        {
            var (x, y, z) = SpawnOnGround();
            return new BuiltWorld(world, x, y, z, standing, provenance, options.Shells,
                                  built.Count > 0 ? built : null, ground.Columns, default, terrain.Ground, ground.ThingLayers,
                                  ground.Enclosures, site.WoolDoors, terrain.SurfaceByLayer, ground.Moves, Ended: ended);
        }

        (int X, int Y, int Z) SpawnOnGround()
        {
            var (x, z) = terrain.Ground.Count > 0
                ? terrain.Ground.Keys.OrderBy(k => (long)k.X * k.X + (long)k.Z * k.Z).ThenBy(k => k.X).ThenBy(k => k.Z).First()
                : (0, 0);
            return (x, PositionSnap.SurfaceY((x, z), terrain.Ground, 1) + 1, z);
        }

        var judged = 0;
        foreach (var stage in BuildStages.All)
        {
            var goesOn = BuildLoop.Run(site, stage);
            if (stage == BuildStages.GamePieces) built.AddRange(StageAnswers.OfGamePieces(site));
            if (stage == BuildStages.Populate) break;
            var ended = options.PastRefusals || provenance.Steps.Count == judged ? null
                : StageEnd.At(new Space(provenance, world, Standing: standing, Surface: terrain.Ground, Mirror: map.Fold), stage);
            if (ended is not null || !goesOn) return Stopped(ended);
            judged = provenance.Steps.Count;
        }

        built.AddRange(StageAnswers.ThingsInStamps(site));
        var dressed = site.Dressing.Placement;
        var (spawnX, spawnY, spawnZ) = standing.Observer is { } observer
            ? ((int)observer.Point.X, (int)observer.Point.Y, (int)observer.Point.Z)
            : SpawnOnGround();
        foreach (var (piece, at) in provenance.OutsideTheWorld)
            built.Add(new Finding(ExportRules.OutsideTheWorld,
                $"{piece.Kind} '{piece.Unit}' reaches y{at.Y} at ({at.X}, {at.Z}), outside the world, and none of it is built",
                Severity.Complaint, Subjects: [piece.Unit]));

        var colourless = StageAnswers.CapturePointsShowColour(world, standing).ToList();
        List<Finding>? complaints = built.Count > 0 || dressed.Declines.Count > 0 || colourless.Count > 0
            ? [.. built, .. dressed.Declines, .. colourless]
            : null;
        return new BuiltWorld(world, spawnX, spawnY, spawnZ, standing, provenance, options.Shells, complaints, ground.Columns,
                              dressed, terrain.Ground, ground.ThingLayers, ground.Enclosures, site.WoolDoors, terrain.SurfaceByLayer, ground.Moves, site.Dressing.Context.Regions);
    }

    private static string? MaterialOf(DestroyableIntent goal) => DestroyableStyles.TryParse(goal.Style, out var style)
        ? DestroyableBlocks.Resolve(style, goal.Materials, goal.Size, goal.Core).Materials : goal.Materials;
}
