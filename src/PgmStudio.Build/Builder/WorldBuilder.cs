using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.World;
using PgmStudio.Intent;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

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
        var (world, provenance) = (new VoxelWorld(), new WorldProvenance());
        var standing = new Standing(intent, provenance)
        {
            Fold = map.Fold, DoorsOf = options.DoorsOf ?? (wool => wool.Doors), MaterialOf = DestroyableBlocks.Resolve,
        };
        var site = new BuildSite(map, world, provenance, standing);
        var built = site.Answers;

        BuiltWorld Stopped(StageEnd? ended)
        {
            var (x, y, z) = SpawnOnGround();
            options.MoveKinds?.Paint(site);
            return new BuiltWorld(world, x, y, z, standing, provenance, options.Shells,
                                  built.Count > 0 ? built : null, ground.Columns, default, site.Terrain.Ground, ground.PieceLayers,
                                  ground.Enclosures, site.Terrain.SurfaceByLayer, Ended: ended);
        }

        BlockPlace SpawnOnGround()
        {
            var (x, z) = site.Terrain.Ground.Count > 0
                ? site.Terrain.Ground.Keys.OrderBy(column => column.DistanceTo((0, 0))).ThenBy(column => column).First()
                : new Column(0, 0);
            return (x, site.Terrain.Ground.GetValueOrDefault((x, z), 1) + 1, z);
        }

        var judged = 0;
        foreach (var stage in BuildStages.All)
        {
            var goesOn = BuildLoop.Run(site, stage);
            if (stage == BuildStages.GamePieces) built.AddRange(StageAnswers.OfGamePieces(site).Select(said => said with { Stage = stage }));
            if (stage == BuildStages.Populate) break;
            var ended = options.PastRefusals || provenance.Steps.Count == judged ? null
                : StageEnd.At(new Space(provenance, world, Standing: standing, Surface: site.Terrain.Ground, Mirror: map.Fold), stage);
            if (ended is not null || !goesOn) return Stopped(ended);
            judged = provenance.Steps.Count;
        }

        MarkOverVoid(site.Terrain.Ground.Keys, ground, world, provenance);

        built.AddRange(StageAnswers.PiecesInStamps(site));
        var dressed = site.Dressing.Placement;
        var (spawnX, spawnY, spawnZ) = standing.Observer is { } observer
            ? new BlockPlace((int)observer.Point.X, (int)observer.Point.Y, (int)observer.Point.Z)
            : SpawnOnGround();
        var colourless = StageAnswers.CapturePointsShowColour(world, standing).ToList();
        List<Finding>? complaints = built.Count > 0 || dressed.Declines.Count > 0 || colourless.Count > 0
            ? [.. built, .. dressed.Declines, .. colourless]
            : null;
        options.MoveKinds?.Paint(site);
        return new BuiltWorld(world, spawnX, spawnY, spawnZ, standing, provenance, options.Shells, complaints, ground.Columns,
                              dressed, site.Terrain.Ground, ground.PieceLayers, ground.Enclosures, site.Terrain.SurfaceByLayer, site.Dressing.Context.Regions);
    }

    private static void MarkOverVoid(IEnumerable<Column> columns, BuildGround ground, VoxelWorld world, WorldProvenance provenance)
    {
        var roofed = ground.Enclosures.SelectMany(enclosure => enclosure.Roofed).ToHashSet();
        List<LaidBlock> marks =
        [
            .. columns.Where(cell => !roofed.Contains(cell) && BlockRead.Of(world, cell.X, 0, cell.Z).IsAir)
                .Select(cell => new LaidBlock(cell.X, 0, cell.Z, Blocks.PistonMoving, 0)),
        ];
        if (marks.Count > 0) Commit.Write(world, provenance, BuildOperations.Lay, new PieceId(PieceKinds.Fix, "void-marks", 0), [], [(null, marks)]);
    }
}
