using System.IO.Compression;
using PgmStudio.Domain;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>A stepwise ground read off disk: the box's layout, the palette, and which step the build stands
/// on.</summary>
public sealed class StepwiseHandoverTests
{
    // A 3×4×2 box at (-1, 0, 5): one stone at (0, 2, 6) in the first step, a wool mark beside it in the second,
    // bedrock under the stone in the third.
    private static string Directory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "stepwise_" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "ground.json"),
            """
            {"name":"tiny","symmetry":"none","centre":[0.5,6.0],"origin":[-1,0,5],"size":[3,4,2],
             "palette":[[0,0],[1,0],[35,6],[7,0]],
             "steps":[{"name":"1 a stone","file":"step-01.bin.gz","kind":"ground"},
                      {"name":"2 a mark","file":"step-02.bin.gz","kind":"marks"},
                      {"name":"3 bedrock under it","file":"step-03.bin.gz","kind":"ground"}]}
            """);
        Write(directory, "step-01.bin.gz", (0, 2, 6, 1));
        Write(directory, "step-02.bin.gz", (0, 2, 6, 1), (1, 2, 6, 2));
        Write(directory, "step-03.bin.gz", (0, 2, 6, 1), (0, 1, 6, 3));
        return directory;
    }

    private static void Write(string directory, string file, params (int X, int Y, int Z, byte Index)[] blocks)
    {
        var box = new byte[3 * 4 * 2];
        foreach (var (x, y, z, index) in blocks) box[((x + 1) * 2 + (z - 5)) * 4 + y] = index;
        using var stream = File.Create(Path.Combine(directory, file));
        using var gzip = new GZipStream(stream, CompressionLevel.Fastest);
        gzip.Write(box);
    }

    [Test]
    public async Task A_block_is_read_at_its_world_position_x_outermost_and_y_innermost()
    {
        var steps = StepwiseGround.Read(Directory());

        await Assert.That(steps.Origin).IsEqualTo((-1, 0, 5));
        await Assert.That(steps.Board.Symmetry).IsNull();
        await Assert.That((steps.Board.CentreX, steps.Board.CentreZ)).IsEqualTo((1.0, 6.5));
        await Assert.That(steps.BlockAt(steps.Steps[0], 0, 2, 6)).IsEqualTo((Blocks.Stone, 0));
        await Assert.That(steps.BlockAt(steps.Steps[0], 0, 2, 5)).IsEqualTo((0, 0));
        await Assert.That(steps.BlockAt(steps.Steps[1], 1, 2, 6)).IsEqualTo((35, 6));
        await Assert.That(steps.BlockAt(steps.Steps[0], 9, 2, 6)).IsEqualTo((0, 0));
        await Assert.That(steps.World(steps.Steps[2]).GetBlock(0, 1, 6)).IsEqualTo((Blocks.Bedrock, 0));
    }

    [Test]
    public async Task The_build_stands_on_the_last_step_that_lays_ground()
    {
        var steps = StepwiseGround.Read(Directory());

        await Assert.That(steps.Laid.Name).IsEqualTo("3 bedrock under it");
        await Assert.That(steps.GroundSteps.Select(step => step.Name).ToList())
            .IsEquivalentTo(new[] { "1 a stone", "3 bedrock under it" });
    }

    [Test]
    public async Task A_step_file_the_box_does_not_fit_is_refused()
    {
        var directory = Directory();
        using (var stream = File.Create(Path.Combine(directory, "step-02.bin.gz")))
        using (var gzip = new GZipStream(stream, CompressionLevel.Fastest))
            gzip.Write(new byte[5]);

        await Assert.That(() => StepwiseGround.Read(directory)).Throws<InvalidDataException>();
    }
}
