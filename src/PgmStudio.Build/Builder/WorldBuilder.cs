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
    /// <summary>The world of a sketch layout, its game settings and the places its paint rules name.</summary>
    public static BuiltWorld Build(string layoutJson, MapIntent intent, string? placesJson = null) =>
        BuildOn(PieceReader.Read(layoutJson, intent, placesJson));

    /// <summary>The world of a read map, up to its last stage or the first one refused.</summary>
    public static BuiltWorld BuildOn(ReadMap map)
    {
        var (intent, options, ground) = (map.Intent, map.Options, map.Ground);
        var (world, provenance) = (new VoxelWorld(), new WorldProvenance());
        var standing = new Standing(intent, provenance)
        {
            Fold = map.Fold, DoorsOf = options.DoorsOf ?? (wool => wool.Doors),
            MaterialOf = goal => goal.Counted,
        };
        var site = new BuildSite(map, world, provenance, standing);
        var built = site.Answers;

        BuiltWorld Stopped(StageEnd ended)
        {
            var (x, y, z) = SpawnOn(site.Terrain.Ground);
            return new BuiltWorld(world, x, y, z, standing, provenance, options.Shells,
                                  built.Count > 0 ? built : null, ground.Columns, default, site.Terrain.Ground, ground.PieceLayers,
                                  ground.Enclosures, site.Terrain.SurfaceByLayer, Ended: ended)
            { Rules = site.Rules, TeamColoured = TeamColouring.Apply(site, intent) };
        }

        var judged = 0;
        foreach (var stage in BuildStages.All)
        {
            BuildLoop.Run(site, stage);
            if (stage == BuildStages.GamePieces) built.AddRange(StageAnswers.OfGamePieces(site).Select(said => said with { Stage = stage }));
            if (stage == BuildStages.Populate) break;
            var ended = options.PastRefusals || provenance.Steps.Count == judged ? null
                : StageEnd.At(new Space(provenance, world, Standing: standing, Surface: site.Terrain.Ground, Mirror: map.Fold) { Rules = site.Rules }, stage);
            if (ended is not null) return Stopped(ended);
            judged = provenance.Steps.Count;
        }

        site.Placed.JudgeDrawn();
        site.Close(BuildStages.Populate);
        MarkOverVoid(site.Terrain.Ground.Keys, ground, world, provenance);
        var teamColoured = TeamColouring.Apply(site, intent);

        built.AddRange(StageAnswers.PiecesInStamps(site));
        var dressed = site.Placed.Placement;
        var (spawnX, spawnY, spawnZ) = standing.Observer is { } observer
            ? new BlockPlace((int)observer.Point.X, (int)observer.Point.Y, (int)observer.Point.Z)
            : SpawnOn(site.Terrain.Ground);
        var finished = StageAnswers.CapturePointsShowColour(world, standing).Concat(StageAnswers.FiguresInBlocks(world)).ToList();
        List<Finding>? complaints = built.Count > 0 || dressed.Declines.Count > 0 || finished.Count > 0
            ? [.. built, .. dressed.Declines, .. finished]
            : null;
        return new BuiltWorld(world, spawnX, spawnY, spawnZ, standing, provenance, options.Shells, complaints, ground.Columns,
                              dressed, site.Terrain.Ground, ground.PieceLayers, ground.Enclosures, site.Terrain.SurfaceByLayer, site.Regions) { Rules = site.Rules, TeamColoured = teamColoured };
    }

    /// <summary>The place over the column of <paramref name="ground"/> nearest the origin.</summary>
    internal static BlockPlace SpawnOn(IReadOnlyDictionary<Column, int> ground)
    {
        var (x, z) = ground.Count > 0 ? ground.Keys.OrderBy(column => column.DistanceTo((0, 0))).ThenBy(column => column).First() : new Column(0, 0);
        return (x, ground.GetValueOrDefault((x, z), 1) + 1, z);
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
