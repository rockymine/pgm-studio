using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Eye;

namespace PgmStudio.Render.Tests.Eye;

/// <summary>
/// The block list against the game's own file. The repository holds none of it: the test reads the jar
/// <c>PGM_STUDIO_CLIENT_JAR</c> names, else the one the studio downloaded, and is skipped where neither is there.
/// </summary>
public sealed class BlockListAgainstTheGameTests
{
    /// <summary>The blocks the eye draws nothing for.</summary>
    private static readonly int[] Unmodelled = [Blocks.PistonMoving, Blocks.EndPortal, Blocks.Barrier];

    private static string? Jar()
    {
        if (Environment.GetEnvironmentVariable("PGM_STUDIO_CLIENT_JAR") is { Length: > 0 } named) return named;
        var cached = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "pgm-studio", "textures", "client-1.8.9-3870888a6c3d349d3771a3e9d16c9bf5e076b908.jar");
        return File.Exists(cached) ? cached : null;
    }

    [Test]
    public async Task Every_data_value_and_every_answer_of_the_neighbours_is_drawn()
    {
        if (Jar() is not { } jar) Skip.Test("no client jar on this machine");
        await using var stream = File.OpenRead(Jar()!);
        var textures = BlockTextureSet.FromJar(stream);
        var sprites = new BlockSprites(textures);

        var undrawn = new List<string>();
        foreach (var id in Blocks.All.Select(block => block.Id).Distinct().Where(id => id != Blocks.Air && !Unmodelled.Contains(id)))
            for (var data = 0; data < 16; data++)
                foreach (var around in Answers(id, data).Prepend(null))
                {
                    var quads = sprites.Quads(id, data, around);
                    if (quads is null || quads.Count == 0 || quads.Any(quad => textures.Get(quad.Texture) is null))
                        undrawn.Add($"{id}:{data} {(around is null ? "" : GameState.KeyOf(around))}");
                }

        await Assert.That(undrawn).IsEmpty();
    }

    /// <summary>Every set of properties <see cref="BlockNeighbours"/> can answer for a block.</summary>
    private static IEnumerable<IReadOnlyDictionary<string, string>?> Answers(int id, int data)
    {
        string[] sides = ["north", "east", "south", "west"], flags = ["false", "true"], wires = ["none", "side", "up"];

        IEnumerable<Dictionary<string, string>> Each(IEnumerable<string> properties, string[] words) =>
            properties.Aggregate((IEnumerable<Dictionary<string, string>>)[[]], (made, property) =>
                made.SelectMany(one => words.Select(word => new Dictionary<string, string>(one) { [property] = word })).ToList());

        if (Blocks.Is(id, BlockTag.Stair))
            return Each(["shape"], ["straight", "inner_left", "inner_right", "outer_left", "outer_right"]);
        if (id == Blocks.CobblestoneWall) return Each([.. sides, "up"], flags);
        if (Blocks.Is(id, BlockTag.Fence | BlockTag.Pane) || id is Blocks.IronBars or Blocks.Tripwire) return Each(sides, flags);
        if (id == Blocks.RedstoneWire) return Each(sides, wires);
        if (Blocks.Is(id, BlockTag.FenceGate)) return Each(["in_wall"], flags);
        if (id == Blocks.Vine) return Each(["up"], flags);
        // A stem turns to its fruit only once it is grown.
        if (id is Blocks.PumpkinStem or Blocks.MelonStem) return (data & 7) == 7 ? Each(["facing"], ["up", .. sides]) : [];
        if (id is Blocks.Grass or Blocks.Mycelium) return Each(["snowy"], flags);
        if (Blocks.Is(id, BlockTag.Door))
            return Each(["facing"], sides).SelectMany(facing => Each(["open"], flags), (one, open) => (one, open))
                .SelectMany(two => Each(["hinge"], ["left", "right"]),
                    (two, hinge) => two.one.Concat(two.open).Concat(hinge).ToDictionary());
        return [];
    }
}
