using PgmStudio.Domain;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Stamping;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Sketch;

namespace PgmStudio.Export;

/// <summary>One map built at several of its stages, the copies standing side by side along x in one world, each
/// labelled with its stage on a sign at its south edge — so the stages can be walked one after another and what
/// each step changed is seen in place.
/// <para>A stage is named as the build record names it: <c>shapes</c> (the drawn layers before any standing shape
/// or modifier), <c>shape &lt;id&gt;</c> (the ground once that standing shape settled), <c>modifier &lt;id&gt;</c>
/// (the ground after that modifier), <c>ground</c>, or a stage of
/// <see cref="WorldBuilder.BuildOn"/> (<c>structures</c> … <c>observer</c>). Each copy is a build of its own, stopped at
/// its stage, so it stands exactly as the full build stood at that point. A stepwise ground's stages are its
/// steps, each the box as that step left it, then the same stages of <see cref="WorldBuilder.BuildOn"/>.</para></summary>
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
            for (var i = 0; i < signs.Count; i++)
            {
                world.SetBlock(labelX + i, 1, labelZ, Blocks.Bedrock);
                SignBuilder.PlaceWallSign(world, labelX + i, 1, labelZ + 1, RoomEdge.PosZ, signs[i]);
            }
            nextX = bounds.MaxX + offset + 1 + Gap;
        }

        var (sx, sy, sz) = spawn ?? (0, 1, 0);
        return new Staged(world, sx, sy, sz, copies);
    }

    /// <summary>A stepwise ground built to one stage: a step's name answers the box as that step left it, and a
    /// stage of <see cref="Stages"/> answers <see cref="WorldBuilder.BuildOn"/> over the ground
    /// (<see cref="BuildGround.OfSteps"/>) stopped there. A name that is neither throws.</summary>
    public static Stood BuildAt(StepwiseGround steps, IReadOnlyList<GroundSpace> spaces, MapIntent intent,
                                BuildOptions options, string stage)
    {
        if (steps.Steps.FirstOrDefault(step => step.Name == stage) is { } named)
        {
            var world = steps.World(named);
            var (x, z) = (steps.Origin.X + steps.Size.X / 2, steps.Origin.Z + steps.Size.Z / 2);
            var y = steps.Origin.Y + steps.Size.Y - 1;
            while (y > 0 && world.GetBlock(x, y - 1, z).Id == 0) y--;
            return new Stood(world, x, y, z);
        }
        if (!Stages.Contains(stage)) throw new ArgumentException($"no step or stage is named '{stage}'", nameof(stage));
        return Stood.Of(WorldBuilder.BuildOn(BuildGround.OfSteps(steps, spaces), intent, options with { StopAfter = stage }));
    }

    /// <summary>Every stage a stepwise ground can be built to, in order: each of its steps, then
    /// <see cref="Stages"/>.</summary>
    public static IReadOnlyList<string> StagesOf(StepwiseGround steps) =>
        [.. steps.Steps.Select(step => step.Name), .. Stages];

    /// <summary>The map built to one stage, with the places a paint rule may be held to: a stage of
    /// <see cref="Stages"/> stops <see cref="WorldBuilder.BuildOn"/> there, and a stage of the ground's history
    /// is the ground of the layout stopped after it (<see cref="SketchSteps.Through(string, string)"/>). A name
    /// that is neither throws. With <paramref name="wool"/>, the ground is painted by the stage that laid each
    /// column (<see cref="StageWool"/>).</summary>
    public static BuiltWorld BuildAt(string layoutJson, MapIntent intent, string stage, string? placesJson = null,
                                     bool wool = false)
    {
        var (laid, stopAfter) = Stages.Contains(stage) ? (layoutJson, stage) : (SketchSteps.Through(layoutJson, stage), "ground");
        var built = WorldBuilder.Build(laid, intent, stopAfter, placesJson);
        if (wool) StageWool.Paint(built, laid);
        return built;
    }

    /// <summary>Every stage <paramref name="layoutJson"/> can be built to, in build order: the stages of its
    /// ground's history (<see cref="SketchRasterizer.GroundHistory"/>), then <see cref="Stages"/>.</summary>
    public static IReadOnlyList<string> StagesOf(string layoutJson) =>
        [.. SketchRasterizer.GroundHistory(layoutJson).Select(made => made.Stage), .. Stages];

    /// <summary>The stages <see cref="WorldBuilder.BuildOn"/> can stop after, in build order, with the laid
    /// ground first.</summary>
    public static readonly IReadOnlyList<string> Stages =
        ["ground", "structures", "gameplay", "paint", Carves, "spawner pads", "props", "snow", "score boxes", "observer"];

    /// <summary>The stage that cuts a board's caves into the painted ground.</summary>
    public const string Carves = "carves";

    /// <summary>The stages that stamp what is built rather than lay ground: no prop writes over a course one of
    /// them set (<see cref="WorldBuilder"/>'s dressing pass).</summary>
    public static readonly IReadOnlyList<string> Stamps = ["structures", "gameplay", "spawner pads"];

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
