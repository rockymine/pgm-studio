using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Eye;

namespace PgmStudio.Render.Tests.Eye;

/// <summary>
/// The block list against the game's own file. The repository holds none of it: the test reads the jar
/// <c>PGM_STUDIO_CLIENT_JAR</c> names, else the one the studio downloaded, and is skipped where neither is there.
/// </summary>
public sealed class BlockListAgainstTheGameTests
{
    /// <summary>The blocks the game draws with no model of its own, which nothing here draws either.</summary>
    private static readonly int[] Unmodelled = [Blocks.PistonMoving, Blocks.EndPortal, Blocks.Barrier];

    private static string? Jar()
    {
        if (Environment.GetEnvironmentVariable("PGM_STUDIO_CLIENT_JAR") is { Length: > 0 } named) return named;
        var cached = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "pgm-studio", "textures", "client-1.8.9-3870888a6c3d349d3771a3e9d16c9bf5e076b908.jar");
        return File.Exists(cached) ? cached : null;
    }

    [Test]
    public async Task Every_block_of_the_list_is_drawn_from_its_state_or_a_box_written_for_it()
    {
        if (Jar() is not { } jar) Skip.Test("no client jar on this machine");
        await using var stream = File.OpenRead(Jar()!);
        var textures = BlockTextureSet.FromJar(stream);
        var sprites = new BlockSprites(textures);

        var undrawn = new List<string>();
        foreach (var block in Blocks.All.Where(block => block.Id != Blocks.Air && !Unmodelled.Contains(block.Id)))
        {
            var quads = sprites.Quads(block.Id, block.Data);
            if (quads is null || quads.Count == 0 || quads.Any(quad => textures.Get(quad.Texture) is null))
                undrawn.Add($"{block.Id}:{block.Data} {block.Name}");
        }

        await Assert.That(undrawn).IsEmpty();
    }
}
