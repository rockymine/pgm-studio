using PgmStudio.Geom;
using PgmStudio.Domain;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Stamping;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Export;

/// <summary>One map built at several of its stages, the copies standing side by side along x in one world, each
/// labelled with its stage on a sign at its south edge — so the stages can be walked one after another and what
/// each step changed is seen in place.
/// <para>A stage is named as the build record names it: <c>shapes</c> (the drawn layers before any standing shape
/// or modifier), <c>shape &lt;id&gt;</c> (the ground once that standing shape settled), <c>modifier &lt;id&gt;</c>
/// (the ground after that modifier), <c>ground</c>, or a stage of
/// <see cref="WorldBuilder.BuildOn"/> (<c>structures</c> … <c>observer</c>, each carve as <c>carve &lt;id&gt;</c>). Each copy is a build of its own, stopped at
/// its stage, so it stands exactly as the full build stood at that point.</para></summary>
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
        (int X, int Y, int Z)? spawn = null;

        foreach (var stage in stages)
        {
            var built = buildAt(stage);
            if (built.World.ChunkBounds is not { } bounds) continue;
            var offset = nextX == int.MinValue ? 0 : nextX - bounds.MinX;
            built.World.CopyInto(world, offset, 0);
            copies.Add(new Copy(stage, offset));
            spawn ??= (built.SpawnX, built.SpawnY, built.SpawnZ);

            var signs = Signs(copies.Count, stage);
            var labelX = (bounds.MinX + bounds.MaxX) / 2 + offset - (signs.Count - 1) / 2;
            var labelZ = bounds.MaxZ + 2;
            var middle = (signs.Count - 1) / 2;
            Placer.Place(world, null, new Stamp(
            [
                StampPart.Of("holders", Enumerable.Range(0, signs.Count).Select(i => (i - middle, 0, 0)), Blocks.Bedrock),
                SignBuilder.WallSigns("signs", signs.Select((lines, i) => (i - middle, 0, 1, Side.South, lines))),
            ]), new Placement(null, labelX + middle, labelZ, new Height.Absolute(1)));
            nextX = bounds.MaxX + offset + 1 + Gap;
        }

        var (sx, sy, sz) = spawn ?? (0, 1, 0);
        return new Staged(world, sx, sy, sz, copies);
    }

    /// <summary>The map built to one stage, with the places a paint rule may be held to: a stage of
    /// <see cref="BuildStagesOf"/> stops <see cref="WorldBuilder.BuildOn"/> there, and a stage of the ground's history
    /// is the ground of the layout stopped after it (<see cref="SketchSteps.Through(string, string)"/>). A name
    /// that is neither throws. With <paramref name="wool"/>, the ground is painted by the stage that laid each
    /// column (<see cref="StageWool"/>).</summary>
    public static BuiltWorld BuildAt(string layoutJson, MapIntent intent, string stage, string? placesJson = null,
                                     bool wool = false)
    {
        var (laid, stopAfter) = BuildStagesOf(layoutJson).Contains(stage)
            ? (layoutJson, stage)
            : (SketchSteps.Through(layoutJson, stage), "ground");
        var built = WorldBuilder.Build(laid, intent, stopAfter, placesJson);
        if (wool) StageWool.Paint(built, laid);
        return built;
    }

    /// <summary>Every stage <paramref name="layoutJson"/> can be built to, in build order: the stages of its
    /// ground's history (<see cref="SketchRasterizer.GroundHistory"/>), then <see cref="BuildStagesOf"/>.</summary>
    public static IReadOnlyList<string> StagesOf(string layoutJson) =>
        [.. SketchRasterizer.GroundHistory(layoutJson).Select(made => made.Stage), .. BuildStagesOf(layoutJson)];

    /// <summary>The stages <see cref="WorldBuilder.BuildOn"/> can stop after on <paramref name="layoutJson"/>, in
    /// build order: <see cref="BeforeCarves"/>, one <c>carve &lt;id&gt;</c> per carve its stack states
    /// (<see cref="SketchRasterizer.CarvesOf"/>), then <see cref="AfterCarves"/>.</summary>
    public static IReadOnlyList<string> BuildStagesOf(string layoutJson) =>
        [.. BeforeCarves, .. SketchRasterizer.CarvesOf(SketchLayout.Stated(layoutJson)).Select(carve => carve.Stage), .. AfterCarves];

    /// <summary>The stages <see cref="WorldBuilder.BuildOn"/> runs before the carves, with the laid ground first.</summary>
    public static readonly IReadOnlyList<string> BeforeCarves =
        [BuildStepKinds.Ground, BuildStepKinds.Structures, BuildStepKinds.Gameplay, BuildStepKinds.Markers, BuildStepKinds.Paint];

    /// <summary>The stages <see cref="WorldBuilder.BuildOn"/> runs after the carves.</summary>
    public static readonly IReadOnlyList<string> AfterCarves =
        [BuildStepKinds.SpawnerPads, BuildStepKinds.Props, BuildStepKinds.Snow, BuildStepKinds.ScoreBoxes, BuildStepKinds.Observer];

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
