using PgmStudio.World;
using PgmStudio.Intent;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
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
    public static BuiltWorld Build(string layoutJson, MapIntent intent, string? stopAfter = null,
                                   string? placesJson = null)
    {
        var woolStyle = BuildOptions.OfSketch(layoutJson, placesJson).Shells.Wool;
        layoutJson = ProjectedLayout.Of(layoutJson, intent, wool => RoomFraming.ShellClearance(wool, woolStyle));
        return BuildOn(BuildGround.OfSketch(layoutJson), intent,
                       BuildOptions.OfSketch(layoutJson, placesJson) with { StopAfter = stopAfter, DoorsOf = WoolDoors.Over(layoutJson, intent) });
    }

    /// <summary>The world an intent builds on a laid ground.</summary>
    public static BuiltWorld BuildOn(BuildGround ground, MapIntent intent, BuildOptions options)
    {
        var map = PieceReader.Read(intent, options);
        intent = map.Intent;
        var columns = ground.Columns;
        var thingLayers = ground.ThingLayers;
        var terrain = ground.Terrain;
        var world = terrain.World;
        int Surface(int x, int z) => PositionSnap.SurfaceY((x, z), terrain.Ground, 1);
        var provenance = terrain.Record;
        var shells = options.Shells;

        var maxBuildHeight = Math.Min(BuildCeiling.Of(BuildCeiling.Surface(terrain.Ground.Values)),
                                      VoxelWorld.MaxHeight - 1);
        var standing = new Standing(intent, provenance)
        {
            Fold = map.Fold, BuiltHeight = maxBuildHeight, DoorsOf = options.DoorsOf ?? (wool => wool.Doors), MaterialOf = MaterialOf,
        };
        var site = new BuildSite(map, ground, standing)
        {
            MarkerFloor = Math.Clamp(maxBuildHeight + BuildCeiling.MarkerOver, 0, VoxelWorld.MaxHeight - GoalMarkerStamper.Size),
        };
        var built = site.Answers;
        built.AddRange(ground.Raised ?? []);

        BuiltWorld Stopped()
        {
            var (x, y, z) = SpawnOnGround();
            return new BuiltWorld(world, x, y, z, standing, provenance, shells,
                                  built.Count > 0 ? built : null, columns, default, terrain.Ground, thingLayers,
                                  ground.Enclosures, site.WoolDoors, terrain.SurfaceByLayer, ground.Moves);
        }

        (int X, int Y, int Z) SpawnOnGround()
        {
            var (x, z) = terrain.Ground.Count > 0
                ? terrain.Ground.Keys.OrderBy(k => (long)k.X * k.X + (long)k.Z * k.Z).ThenBy(k => k.X).ThenBy(k => k.Z).First()
                : (0, 0);
            return (x, Surface(x, z) + 1, z);
        }

        if (options.StopAfter == BuildStages.Ground) return Stopped();
        provenance.Stage = BuildStages.GamePieces;

        foreach (var enclosure in ground.Enclosures ?? [])
        {
            var runs = enclosure.BedrockRuns(columns).ToList();
            if (runs.Count == 0) continue;
            var frame = new Frame(ColumnRect.Around(runs.Select(run => (run.X, run.Z))).Centre);
            var foot = Math.Max(runs.Min(run => run.YFloor), 0);
            Placer.Place(world, provenance, new Stamp([StampPart.Of("rim", runs.Select(run => (run, Local: frame.ToLocal((run.X, run.Z)))).SelectMany(at =>
                    Enumerable.Range(Math.Max(at.run.YFloor, 0), Math.Max(0, Math.Min(at.run.YTop, VoxelWorld.MaxHeight) - Math.Max(at.run.YFloor, 0)))
                        .Select(y => (at.Local.X, y - foot, at.Local.Z))), Blocks.Bedrock)]),
                new Placement(frame, new Height.Absolute(foot)), new PieceId(PieceKinds.Enclosure, enclosure.Id, 0));
        }

        var goesOn = BuildLoop.Run(site, BuildStages.GamePieces);
        built.AddRange(StageAnswers.OfGamePieces(site));
        if (!goesOn || !BuildLoop.Run(site, BuildStages.Paint) || !BuildLoop.Run(site, BuildStages.Caves) || !BuildLoop.Run(site, BuildStages.Fluids)) return Stopped();

        BuildLoop.Run(site, BuildStages.Populate);
        built.AddRange(StageAnswers.ThingsInStamps(site));
        BiomeScope.Paint(world, options.Biome, map.Fold.Canonical);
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
        return new BuiltWorld(world, spawnX, spawnY, spawnZ, standing, provenance, shells, complaints, columns,
                              dressed, terrain.Ground, thingLayers, ground.Enclosures, site.WoolDoors, terrain.SurfaceByLayer, ground.Moves, site.Dressing.Context.Regions);
    }

    private static string? MaterialOf(DestroyableIntent goal) => DestroyableStyles.TryParse(goal.Style, out var style)
        ? DestroyableBlocks.Resolve(style, goal.Materials, goal.Size, goal.Core).Materials : goal.Materials;
}
