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
/// <para>A stage is named as the build record names it: <c>shapes</c> (the drawn layers before any modifier),
/// <c>modifier &lt;id&gt;</c> (the ground after that modifier), <c>ground</c>, or a stage of
/// <see cref="WorldBuilder.BuildOn"/> (<c>structures</c> … <c>observer</c>). Each copy is a build of its own, stopped at
/// its stage, so it stands exactly as the full build stood at that point.</para></summary>
public static class StagedWorld
{
    /// <summary>One copy: the stage it shows and how far along x it was moved.</summary>
    public readonly record struct Copy(string Stage, int OffsetX);

    /// <summary>The copies in one world, the world spawn on the first copy's, and where each copy stands.</summary>
    public sealed record Staged(VoxelWorld World, int SpawnX, int SpawnY, int SpawnZ, IReadOnlyList<Copy> Copies);

    /// <summary>The air between two copies, in blocks.</summary>
    public const int Gap = 16;

    /// <summary>Build <paramref name="layoutJson"/> and <paramref name="intent"/> at each of
    /// <paramref name="stages"/>, in the order given, and stand the copies side by side. A stage the map does not
    /// have (a modifier id it does not state, a word no stage answers to) throws.</summary>
    public static Staged SideBySide(string layoutJson, MapIntent intent, IReadOnlyList<string> stages)
    {
        var world = new VoxelWorld();
        var copies = new List<Copy>();
        var nextX = int.MinValue;
        (int X, int Y, int Z)? spawn = null;

        foreach (var stage in stages)
        {
            var built = BuildAt(layoutJson, intent, stage);
            if (built.World.ChunkBounds is not { } bounds) continue;
            var offset = nextX == int.MinValue ? 0 : nextX - bounds.MinX;
            built.World.CopyInto(world, offset, 0);
            copies.Add(new Copy(stage, offset));
            spawn ??= (built.SpawnX, built.SpawnY, built.SpawnZ);

            var labelX = (bounds.MinX + bounds.MaxX) / 2 + offset;
            var labelZ = bounds.MaxZ + 2;
            world.SetBlock(labelX, 1, labelZ, Blocks.Bedrock);
            SignBuilder.PlaceWallSign(world, labelX, 1, labelZ + 1, RoomEdge.PosZ,
                [new SignLine($"stage {copies.Count}", Bold: true), .. Lines(stage)]);
            nextX = bounds.MaxX + offset + 1 + Gap;
        }

        var (sx, sy, sz) = spawn ?? (0, 1, 0);
        return new Staged(world, sx, sy, sz, copies);
    }

    /// <summary>The map built to one stage.</summary>
    public static BuiltWorld BuildAt(string layoutJson, MapIntent intent, string stage)
    {
        if (stage == "shapes") return WorldBuilder.Build(SketchSteps.Through(layoutJson, 0), intent, "ground");
        if (stage.StartsWith("modifier ", StringComparison.Ordinal))
        {
            var id = stage["modifier ".Length..];
            var running = (SketchLayout.Parse(layoutJson)?.Modifiers ?? []).Where(modifier => !modifier.Off).ToList();
            var at = running.FindIndex(modifier => modifier.Id == id);
            if (at < 0) throw new ArgumentException($"the map states no running modifier '{id}'", nameof(stage));
            return WorldBuilder.Build(SketchSteps.Through(layoutJson, at + 1), intent, "ground");
        }
        if (!Stages.Contains(stage)) throw new ArgumentException($"no stage is named '{stage}'", nameof(stage));
        return WorldBuilder.Build(layoutJson, intent, stage);
    }

    /// <summary>Every stage <paramref name="layoutJson"/> can be built to, in build order: <c>shapes</c>, a
    /// <c>modifier &lt;id&gt;</c> for each modifier that is not switched off, then <see cref="Stages"/>.</summary>
    public static IReadOnlyList<string> StagesOf(string layoutJson) =>
        ["shapes",
         .. (SketchLayout.Parse(layoutJson)?.Modifiers ?? []).Where(modifier => !modifier.Off)
                                                              .Select(modifier => $"modifier {modifier.Id}"),
         .. Stages];

    /// <summary>The stages <see cref="WorldBuilder.BuildOn"/> can stop after, in build order, with the laid
    /// ground first.</summary>
    public static readonly IReadOnlyList<string> Stages =
        ["ground", "structures", "gameplay", "paint", "carves", "spawner pads", "props", "score boxes", "observer"];

    // A stage's name over the sign's three remaining lines, at most fifteen characters each.
    private static IEnumerable<SignLine> Lines(string stage)
    {
        var words = stage.Split(' ');
        var line = "";
        var lines = new List<SignLine>();
        foreach (var word in words)
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > 15) { lines.Add(new SignLine(line)); line = ""; }
            line = line.Length == 0 ? word : $"{line} {word}";
        }
        if (line.Length > 0) lines.Add(new SignLine(line));
        return lines.Take(3);
    }
}
