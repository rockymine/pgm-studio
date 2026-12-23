using PgmStudio.Build.Builder;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Export;

/// <summary>One map built to several of its stages, each copy signed with its stage at its south edge.</summary>
public static class StagedWorld
{
    /// <summary>One copy: the stage it shows and how far along x it was moved.</summary>
    public readonly record struct Copy(string Stage, int OffsetX);

    /// <summary>The copies in one world, the world spawn on the first copy's, and where each copy stands.</summary>
    public sealed record Staged(VoxelWorld World, int SpawnX, int SpawnY, int SpawnZ, IReadOnlyList<Copy> Copies);

    /// <summary>The air between two copies, in blocks.</summary>
    public const int Gap = 16;

    /// <summary>One stage's world and the spawn it states.</summary>
    public readonly record struct Stood(VoxelWorld World, int SpawnX, int SpawnY, int SpawnZ)
    {
        /// <summary>A build's world and its spawn.</summary>
        public static Stood Of(BuiltWorld built) => new(built.World, built.SpawnX, built.SpawnY, built.SpawnZ);
    }

    /// <summary>Build <paramref name="layoutJson"/> and <paramref name="intent"/> at each of
    /// <paramref name="stages"/>, in the order given, and stand the copies side by side; with
    /// <paramref name="wool"/>, each copy's ground painted by the stage that laid it (<see cref="StageWool"/>). A
    /// stage the map does not have (a modifier id it does not state, a word no stage answers to) throws.</summary>
    public static Staged SideBySide(string layoutJson, MapIntent intent, IReadOnlyList<string> stages,
                                    string? placesJson = null, bool wool = false) =>
        SideBySide(stages, stage => Stood.Of(BuildAt(layoutJson, intent, stage, placesJson, wool)));

    /// <summary>Stand <paramref name="buildAt"/>'s world for each of <paramref name="stages"/> side by side along
    /// x, in the order given, each signed with its number and its stage on bedrock blocks past its south edge —
    /// as many signs side by side as the name needs (<see cref="Signs"/>) — the world spawn on the first copy's.</summary>
    public static Staged SideBySide(IReadOnlyList<string> stages, Func<string, Stood> buildAt)
    {
        var world = new VoxelWorld();
        var copies = new List<Copy>();
        var nextX = int.MinValue;
        BlockPlace? spawn = null;

        foreach (var stage in stages)
        {
            var built = buildAt(stage);
            if (built.World.ChunkBounds is not { } bounds) continue;
            var offset = nextX == int.MinValue ? 0 : nextX - bounds.MinX;
            built.World.CopyInto(world, offset, 0);
            copies.Add(new Copy(stage, offset));
            spawn ??= (built.SpawnX, built.SpawnY, built.SpawnZ);

            var signs = Signs(copies.Count, stage);
            var labelX = (bounds.MinX + bounds.LastX) / 2 + offset - (signs.Count - 1) / 2;
            var labelZ = bounds.MaxZ + 1;
            var middle = (signs.Count - 1) / 2;
            Placer.Place(world, new WorldProvenance(), new Stamp(
            [
                StampPart.Of(StampParts.Holders, Enumerable.Range(0, signs.Count).Select(i => new BlockPlace(i - middle, 0, 0)), Blocks.Bedrock),
                SignRecipe.OnWalls(StampParts.Signs, [.. signs.Select((lines, i) => new WallSign((i - middle, 0, 1), Side.South, lines))]),
            ]), new Placement(new Frame((labelX + middle, labelZ)), new Height.Absolute(1)), new PieceId(PieceKinds.Marker, stage, 0));
            nextX = bounds.MaxX + offset + Gap;
        }

        var (sx, sy, sz) = spawn ?? (0, 1, 0);
        return new Staged(world, sx, sy, sz, copies);
    }

    /// <summary>The map built to one stage or one move of its ground, painted by what laid it with <paramref name="wool"/>.</summary>
    public static BuiltWorld BuildAt(string layoutJson, MapIntent intent, string stage, string? placesJson = null,
                                     bool wool = false)
    {
        var (laid, stopAfter) = BuildStagesOf(layoutJson).Contains(stage)
            ? (layoutJson, stage)
            : (SketchSteps.Through(layoutJson, stage), BuildStages.Ground);
        var built = WorldBuilder.Build(laid, intent, stopAfter, placesJson);
        if (wool) StageWool.Paint(built, laid);
        return built;
    }

    /// <summary>Every name <paramref name="layoutJson"/> can be built to: the moves of its ground, then its stages.</summary>
    public static IReadOnlyList<string> StagesOf(string layoutJson) =>
        [.. SketchRasterizer.GroundHistory(layoutJson).Select(move => move.Name), .. BuildStagesOf(layoutJson)];

    /// <summary>The stages <see cref="WorldBuilder.BuildOn"/> can stop after on <paramref name="layoutJson"/>:
    /// <see cref="BuildStages.All"/>, each carve its stack states ahead of the caves.</summary>
    public static IReadOnlyList<string> BuildStagesOf(string layoutJson) =>
        [.. BuildStages.All.SelectMany(stage => stage == BuildStages.Caves
            ? SketchRasterizer.CarvesOf(SketchLayout.Stated(layoutJson)).Select(carve => GroundMove.NameOf(carve.Id.Kind, carve.Id.Unit)).Distinct().Append(stage) : [stage])];

    /// <summary>The characters a sign line holds.</summary>
    public const int SignLineLength = 15;

    /// <summary>The signs the <paramref name="number"/>th stage is named on, read left to right: the first leads
    /// with its number, and the whole name runs on, a word to a line where it fits and cut where a word is longer
    /// than a line, over as many signs of four lines as it takes.</summary>
    public static IReadOnlyList<IReadOnlyList<SignLine>> Signs(int number, string stage)
    {
        var lines = new List<SignLine> { new($"stage {number}", Bold: true) };
        var line = "";
        foreach (var word in stage.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > SignLineLength) { lines.Add(new SignLine(line)); line = ""; }
            line = line.Length == 0 ? word : $"{line} {word}";
            while (line.Length > SignLineLength)
            {
                lines.Add(new SignLine(line[..SignLineLength]));
                line = line[SignLineLength..];
            }
        }
        if (line.Length > 0) lines.Add(new SignLine(line));
        return [.. lines.Chunk(4).Select(sign => (IReadOnlyList<SignLine>)sign)];
    }
}
