using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.StageCopies;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Builder;

/// <summary>One map built to several of its stages, each copy signed with its stage at its south edge.</summary>
public static class StagedWorld
{
    /// <summary>One copy: the stage it shows and how far along x it was moved.</summary>
    public readonly record struct Copy(string Stage, int OffsetX);

    /// <summary>The copies in one world, each a piece of its record, with the world spawn on the first copy's.</summary>
    public sealed record Staged(VoxelWorld World, WorldProvenance Record, int SpawnX, int SpawnY, int SpawnZ, IReadOnlyList<Copy> Copies);

    /// <summary>The air between two copies, in blocks.</summary>
    public const int Gap = 16;

    /// <summary>One stage's world and the spawn it states.</summary>
    public readonly record struct Stood(VoxelWorld World, int SpawnX, int SpawnY, int SpawnZ)
    {
        /// <summary>A build's world and its spawn.</summary>
        public static Stood Of(BuiltWorld built) => new(built.World, built.SpawnX, built.SpawnY, built.SpawnZ);
    }

    /// <summary><paramref name="built"/> at each of <paramref name="stages"/> side by side, in <see cref="StageWool"/> with <paramref name="wool"/>.</summary>
    public static Staged SideBySide(BuiltWorld built, string layoutJson, IReadOnlyList<string> stages, bool wool = false) =>
        SideBySide(stages, stage => Stood.Of(At(built, layoutJson, stage, wool)));

    /// <summary>The world <paramref name="buildAt"/> answers for each of <paramref name="stages"/>, side by side along x in that order.</summary>
    public static Staged SideBySide(IReadOnlyList<string> stages, Func<string, Stood> buildAt)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        var copies = new List<Copy>();
        ColumnRect? last = null;
        BlockPlace? spawn = null;

        foreach (var stage in stages)
        {
            var built = buildAt(stage);
            if (built.World.ChunkBounds is not { } bounds) continue;
            var offset = last is { } before ? new Span(bounds.MinX, before.Strip(Side.East, Gap).MaxX).Length : 0;
            var frame = new Frame((offset, 0));
            var piece = new PieceId(PieceKinds.Object, stage, copies.Count);
            Placer.Place(world, record, StageCopyRecipe.Build(new(built.World, copies.Count + 1, stage)),
                new Placement(frame, new Height.Absolute(0)), piece);
            Commit.Tint(world, record, piece, frame.ToMap(bounds).Cells(), column =>
            {
                var (x, z) = frame.ToLocal(column);
                return built.World.GetBiome(x, z);
            });
            copies.Add(new Copy(stage, offset));
            spawn ??= (built.SpawnX, built.SpawnY, built.SpawnZ);
            last = frame.ToMap(bounds);
        }

        var (sx, sy, sz) = spawn ?? (0, 1, 0);
        return new Staged(world, record, sx, sy, sz, copies);
    }

    /// <summary><paramref name="built"/> as it stood after one of its stages, read from its record; a name it lacks throws.</summary>
    /// <param name="built">The build, which stays as it is.</param>
    /// <param name="layoutJson">The sketch layout it was built from.</param>
    /// <param name="stage">A name of <see cref="StagesOf"/> the build reached (<see cref="Reached"/>).</param>
    /// <param name="wool">Whether its ground is painted by what laid it.</param>
    public static BuiltWorld At(BuiltWorld built, string layoutJson, string stage, bool wool = false)
    {
        var stages = RecordStages.Through(built.Provenance, layoutJson);
        if (!stages.TryGetValue(stage, out var through))
            throw new ArgumentException($"the map has no stage named '{stage}'", nameof(stage));
        if (stage == BuildStages.Populate && !wool) return built;

        var world = built.Provenance.Played(through);
        world.Furnish(built.World, entities: stage == BuildStages.Populate);
        var record = through > 0 ? built.Provenance.After(built.Provenance.Steps[through - 1]) : new WorldProvenance();
        var standing = new Standing(built.Intent, record)
        {
            Fold = built.Standing.Fold, DoorsOf = built.Standing.DoorsOf, MaterialOf = built.Standing.MaterialOf, MeasuredCeiling = built.Standing.MeasuredCeiling,
        };
        var last = stage == BuildStages.Populate;
        var staged = built with
        {
            World = world, Provenance = record, Standing = standing,
            Declined = last ? built.Declined : null, Dressing = last ? built.Dressing : default, Regions = last ? built.Regions : null,
            Ended = built.Ended?.Stage == stage ? built.Ended : null,
        };
        if (!BuildStagesOf(layoutJson).Contains(stage))
        {
            var columns = StagedGround.ColumnsOf(record, built.Columns ?? [], layoutJson);
            var terrain = TerrainBuilder.Read(world, record, columns, built.PieceLayers);
            staged = staged with
            {
                Columns = columns, Ground = terrain.Ground, SurfaceByLayer = terrain.SurfaceByLayer,
                Enclosures = [.. (built.Enclosures ?? []).Where(enclosure => stages[enclosure.MoveOf(enclosure.Laid[^1]).Name] <= through)],
            };
        }
        if (!last)
        {
            var (x, y, z) = WorldBuilder.SpawnOn(staged.Surface);
            staged = staged with { SpawnX = x, SpawnY = y, SpawnZ = z };
        }
        if (wool) StageWool.Of(layoutJson).Paint(world, record, staged.Columns ?? []);
        return staged;
    }

    /// <summary>Whether <paramref name="built"/> went on as far as <paramref name="stage"/> before anything ended it.</summary>
    public static bool Reached(BuiltWorld built, string stage) =>
        built.Ended is not { } ended || Order(stage) <= Order(ended.Stage);

    private static int Order(string stage) =>
        Array.IndexOf(BuildStages.All, stage) is >= 0 and var at ? at
        : Array.IndexOf(BuildStages.All, stage.StartsWith($"{PieceKinds.Carve}:", StringComparison.Ordinal) ? BuildStages.Caves : BuildStages.Ground);

    /// <summary>Every name <paramref name="layoutJson"/> can be built to: the moves of its ground, then its stages.</summary>
    public static IReadOnlyList<string> StagesOf(string layoutJson) =>
        [.. SketchRasterizer.GroundHistory(layoutJson).Select(move => move.Name), .. BuildStagesOf(layoutJson)];

    /// <summary>The stages <see cref="WorldBuilder.BuildOn"/> can stop after on <paramref name="layoutJson"/>:
    /// <see cref="BuildStages.All"/>, each carve its stack states ahead of the caves.</summary>
    public static IReadOnlyList<string> BuildStagesOf(string layoutJson) =>
        [.. BuildStages.All.SelectMany(stage => stage == BuildStages.Caves
            ? CarveReader.Of(layoutJson).Select(carve => GroundMove.NameOf(carve.Id.Kind, carve.Id.Unit)).Distinct().Append(stage) : [stage])];
}
