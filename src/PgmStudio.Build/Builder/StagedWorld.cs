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

    /// <summary>The map built at each of <paramref name="stages"/> side by side, in <see cref="StageWool"/> with <paramref name="wool"/>.</summary>
    public static Staged SideBySide(string layoutJson, MapIntent intent, IReadOnlyList<string> stages,
                                    string? placesJson = null, bool wool = false) =>
        SideBySide(stages, stage => Stood.Of(BuildAt(layoutJson, intent, stage, placesJson, wool)));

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

    /// <summary>The map built to one stage or one move of its ground, painted by what laid it with <paramref name="wool"/>.</summary>
    public static BuiltWorld BuildAt(string layoutJson, MapIntent intent, string stage, string? placesJson = null,
                                     bool wool = false)
    {
        var (laid, stopAfter) = BuildStagesOf(layoutJson).Contains(stage)
            ? (layoutJson, stage)
            : (SketchSteps.Through(layoutJson, stage), BuildStages.Ground);
        var map = PieceReader.Read(laid, intent, placesJson);
        return WorldBuilder.BuildOn(map with { Options = map.Options with { StopAfter = stopAfter, MoveKinds = wool ? StageWool.Of(laid) : null } });
    }

    /// <summary>Every name <paramref name="layoutJson"/> can be built to: the moves of its ground, then its stages.</summary>
    public static IReadOnlyList<string> StagesOf(string layoutJson) =>
        [.. SketchRasterizer.GroundHistory(layoutJson).Select(move => move.Name), .. BuildStagesOf(layoutJson)];

    /// <summary>The stages <see cref="WorldBuilder.BuildOn"/> can stop after on <paramref name="layoutJson"/>:
    /// <see cref="BuildStages.All"/>, each carve its stack states ahead of the caves.</summary>
    public static IReadOnlyList<string> BuildStagesOf(string layoutJson) =>
        [.. BuildStages.All.SelectMany(stage => stage == BuildStages.Caves
            ? CarveReader.Of(layoutJson).Select(carve => GroundMove.NameOf(carve.Id.Kind, carve.Id.Unit)).Distinct().Append(stage) : [stage])];
}
